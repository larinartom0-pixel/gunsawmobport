using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class HGPostSplashIntro : MonoBehaviour
{
    private const string VideoRelativePath = "HGIntro/intro.mp4";
    private const string AudioRelativePath = "HGIntro/intro.mp3";
    public static bool IsPlaying { get; private set; }
    private static bool playedThisLaunch;

    private Canvas canvas;
    private RawImage videoImage;
    private AspectRatioFitter aspectFitter;
    private VideoPlayer videoPlayer;
    private AudioSource audioSource;
    private RenderTexture renderTexture;
    private float previousTimeScale;
    private bool previousAudioPause;
    private bool videoFinished;
    private bool videoError;
    private bool initialized;
    private bool finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (playedThisLaunch || Application.isBatchMode) return;
        playedThisLaunch = true;
        GameObject host = new GameObject("HG Post Splash Intro");
        DontDestroyOnLoad(host);
        HGPostSplashIntro intro = host.AddComponent<HGPostSplashIntro>();
        intro.InitializeImmediately();
    }

    private IEnumerator Start()
    {
        InitializeImmediately();

        yield return RunIntro();
    }

    private void InitializeImmediately()
    {
        if (initialized) return;
        initialized = true;
        IsPlaying = true;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        BuildOverlay();
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    private IEnumerator RunIntro()
    {
        Texture2D[] frames = Resources.LoadAll<Texture2D>("HGIntroFrames");
        if (frames != null && frames.Length > 0)
        {
            Array.Sort(frames, delegate(Texture2D a, Texture2D b)
            {
                return string.CompareOrdinal(a != null ? a.name : string.Empty,
                    b != null ? b.name : string.Empty);
            });

            string frameAudioUrl = StreamingUrl(AudioRelativePath);
            using (UnityWebRequest frameAudioRequest =
                UnityWebRequestMultimedia.GetAudioClip(frameAudioUrl, AudioType.MPEG))
            {
                yield return frameAudioRequest.SendWebRequest();
                if (frameAudioRequest.result == UnityWebRequest.Result.Success)
                    audioSource.clip = DownloadHandlerAudioClip.GetContent(frameAudioRequest);
            }

            videoImage.color = Color.white;
            videoImage.texture = frames[0];
            aspectFitter.aspectRatio = frames[0].width / (float)frames[0].height;

            const float frameRate = 15f;
            float holdUntil = Time.realtimeSinceStartup + 4f;
            int steadyFrames = 0;
            while (steadyFrames < 3 && Time.realtimeSinceStartup < holdUntil)
            {
                yield return null;
                steadyFrames = Time.unscaledDeltaTime < 0.08f ? steadyFrames + 1 : 0;
            }

            if (audioSource.clip != null) audioSource.Play();
            float elapsed = 0f;
            float duration = frames.Length / frameRate;
            while (elapsed < duration)
            {
                int index = Mathf.Clamp(Mathf.FloorToInt(elapsed * frameRate), 0, frames.Length - 1);
                videoImage.texture = frames[index];
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / frameRate);
            }
            while (audioSource.clip != null && audioSource.isPlaying)
                yield return null;

            Finish();
            yield break;
        }

        string videoUrl = StreamingUrl(VideoRelativePath);
        string audioUrl = StreamingUrl(AudioRelativePath);
        if (videoUrl.StartsWith("jar:", StringComparison.OrdinalIgnoreCase))
        {
            using (UnityWebRequest videoRequest = UnityWebRequest.Get(videoUrl))
            {
                yield return videoRequest.SendWebRequest();
                if (videoRequest.result == UnityWebRequest.Result.Success)
                {
                    string localDirectory = Path.Combine(Application.persistentDataPath, "HGIntro");
                    Directory.CreateDirectory(localDirectory);
                    string localVideo = Path.Combine(localDirectory, "intro.mp4");
                    File.WriteAllBytes(localVideo, videoRequest.downloadHandler.data);
                    videoUrl = localVideo.Replace('\\', '/');
                }
                else
                {
                    Finish();
                    yield break;
                }
            }
        }
        videoPlayer.url = videoUrl;
        videoPlayer.loopPointReached += OnVideoFinished;
        videoPlayer.errorReceived += OnVideoError;
        videoPlayer.Prepare();

        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(audioUrl, AudioType.MPEG))
        {
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
                audioSource.clip = DownloadHandlerAudioClip.GetContent(request);
        }

        float prepareDeadline = Time.realtimeSinceStartup + 12f;
        while (!videoPlayer.isPrepared && !videoError && Time.realtimeSinceStartup < prepareDeadline)
            yield return null;

        if (videoPlayer.isPrepared && !videoError)
        {
            int width = Mathf.Max(16, (int)videoPlayer.width);
            int height = Mathf.Max(16, (int)videoPlayer.height);
            renderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            renderTexture.Create();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = renderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = previous;
            videoPlayer.targetTexture = renderTexture;
            videoImage.texture = renderTexture;
            videoImage.color = Color.white;
            aspectFitter.aspectRatio = width / (float)height;
            videoPlayer.Play();
            if (audioSource.clip != null) audioSource.Play();

            float duration = Mathf.Max((float)videoPlayer.length,
                audioSource.clip != null ? audioSource.clip.length : 0f);
            float deadline = Time.realtimeSinceStartup + Mathf.Max(2f, duration + 2f);
            while (!videoFinished && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        Finish();
    }

    private void BuildOverlay()
    {
        GameObject canvasObject = new GameObject("HG Intro Canvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.anchorMin = Vector2.zero;
        canvasRect.anchorMax = Vector2.one;
        canvasRect.offsetMin = canvasRect.offsetMax = Vector2.zero;

        GameObject blackObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
        blackObject.transform.SetParent(canvasObject.transform, false);
        RectTransform blackRect = blackObject.GetComponent<RectTransform>();
        blackRect.anchorMin = Vector2.zero;
        blackRect.anchorMax = Vector2.one;
        blackRect.offsetMin = blackRect.offsetMax = Vector2.zero;
        Image black = blackObject.GetComponent<Image>();
        black.color = Color.black;
        black.raycastTarget = true;

        GameObject videoObject = new GameObject("Video", typeof(RectTransform), typeof(RawImage),
            typeof(AspectRatioFitter));
        videoObject.transform.SetParent(canvasObject.transform, false);
        RectTransform videoRect = videoObject.GetComponent<RectTransform>();
        videoRect.anchorMin = Vector2.zero;
        videoRect.anchorMax = Vector2.one;
        videoRect.offsetMin = videoRect.offsetMax = Vector2.zero;
        videoImage = videoObject.GetComponent<RawImage>();
        videoImage.color = Color.black;
        videoImage.raycastTarget = true;
        aspectFitter = videoObject.GetComponent<AspectRatioFitter>();
        aspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspectFitter.aspectRatio = 16f / 9f;

        videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.waitForFirstFrame = true;
        videoPlayer.skipOnDrop = true;
        videoPlayer.isLooping = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.ignoreListenerPause = true;
        audioSource.volume = 1f;
    }

    private void OnVideoFinished(VideoPlayer source) { videoFinished = true; }
    private void OnVideoError(VideoPlayer source, string message)
    {
        videoError = true;
        videoFinished = true;
    }

    private static string StreamingUrl(string relative)
    {
        string path = Path.Combine(Application.streamingAssetsPath, relative).Replace('\\', '/');
        if (path.Contains("://")) return path;
        return new Uri(path).AbsoluteUri;
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        IsPlaying = false;
        AudioListener.pause = previousAudioPause;
        Time.timeScale = previousTimeScale;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.Stop();
        }
        if (audioSource != null) audioSource.Stop();
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
