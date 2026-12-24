using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

[DefaultExecutionOrder(-500)]
public sealed class HGLevelEditorTouch : MonoBehaviour
{
    private const float PressDelay = 0.07f;
    private const float MoveToPress = 14f;

    private LevelEditor editor;
    private int sceneHandle = int.MinValue;
    private int primaryId = -1;
    private float primaryStart;
    private Vector2 primaryStartPos;
    private bool leftHeld, rightHeld, primaryOnUi;
    private float lastPinch;
    private readonly List<RaycastResult> hits = new List<RaycastResult>(8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectOfType<HGLevelEditorTouch>() != null) return;
        var go = new GameObject("HG Level Editor Touch");
        DontDestroyOnLoad(go);
        go.AddComponent<HGLevelEditorTouch>();
    }

    private void Update()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.handle != sceneHandle)
        {
            sceneHandle = scene.handle;
            ReleaseAll();
            editor = FindObjectOfType<LevelEditor>();
        }
        if (editor == null || !(Application.isMobilePlatform || Input.touchSupported))
            return;

        int count = Input.touchCount;
        if (count == 0)
        {
            ReleaseAll();
            return;
        }

        if (count >= 2)
        {
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            if (leftHeld) { HGInput.SetVirtualKey(KeyCode.Mouse0, false); leftHeld = false; }
            primaryId = -2;
            if (OverUi(a) && OverUi(b)) return;
            Vector2 mid = (a.position + b.position) * 0.5f;
            HGInput.SetVirtualMousePosition(mid);
            if (!rightHeld) { HGInput.SetVirtualKey(KeyCode.Mouse1, true); rightHeld = true; }
            float dist = Vector2.Distance(a.position, b.position);
            Camera cam = Camera.main;
            if (cam != null && lastPinch > 1f && dist > 1f)
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * (lastPinch / dist), 1f, 50f);
            lastPinch = dist;
            return;
        }

        lastPinch = 0f;
        if (rightHeld) { HGInput.SetVirtualKey(KeyCode.Mouse1, false); rightHeld = false; }

        Touch t = Input.GetTouch(0);
        if (t.phase == TouchPhase.Began)
        {
            primaryId = t.fingerId;
            primaryStart = Time.unscaledTime;
            primaryStartPos = t.position;
            primaryOnUi = HGInput.IsUiPointer(t.fingerId) || OverUi(t);
        }
        if (t.fingerId != primaryId || primaryOnUi) return;

        bool ending = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
        HGInput.SetVirtualMousePosition(t.position);
        if (!leftHeld)
        {
            bool ready = Time.unscaledTime - primaryStart >= PressDelay ||
                         (t.position - primaryStartPos).sqrMagnitude >= MoveToPress * MoveToPress;
            if (ending)
            {
                if (t.phase == TouchPhase.Ended) HGInput.PulseVirtualKey(KeyCode.Mouse0, 2);
                primaryId = -1;
                return;
            }
            if (ready) { HGInput.SetVirtualKey(KeyCode.Mouse0, true); leftHeld = true; }
        }
        else if (ending)
        {
            HGInput.SetVirtualKey(KeyCode.Mouse0, false);
            leftHeld = false;
            primaryId = -1;
        }
    }

    private bool OverUi(Touch touch)
    {
        EventSystem system = EventSystem.current;
        if (system == null) return false;
        hits.Clear();
        var data = new PointerEventData(system) { pointerId = touch.fingerId, position = touch.position };
        system.RaycastAll(data, hits);
        return hits.Count > 0;
    }

    private void ReleaseAll()
    {
        if (leftHeld) HGInput.SetVirtualKey(KeyCode.Mouse0, false);
        if (rightHeld) HGInput.SetVirtualKey(KeyCode.Mouse1, false);
        leftHeld = rightHeld = false;
        primaryId = -1;
        lastPinch = 0f;
    }

    private void OnApplicationPause(bool paused) { if (paused) ReleaseAll(); }
}
