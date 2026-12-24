package com.hgsoft.gunsaw;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.view.Display;
import android.view.Window;
import android.view.WindowManager;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

public final class HGAndroidHelper {
    private HGAndroidHelper() {}

    static String destFolder, callbackObject, callbackMethod;
    static int maxSide = 1024, maxBytes = 1000000;

    public static void pickImage(final Activity activity, String folder, String gameObject, String method, int side, int bytes) {
        destFolder = folder; callbackObject = gameObject; callbackMethod = method;
        maxSide = Math.max(64, side); maxBytes = Math.max(32768, bytes);
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    FragmentManager fm = activity.getFragmentManager();
                    fm.beginTransaction().add(new PickerFragment(), "hg_image_picker").commitAllowingStateLoss();
                } catch (Throwable t) {
                    send("ERR:" + t.getMessage());
                }
            }
        });
    }

    static void send(String message) {
        try {
            Class<?> unity = Class.forName("com.unity3d.player.UnityPlayer");
            unity.getMethod("UnitySendMessage", String.class, String.class, String.class)
                 .invoke(null, callbackObject, callbackMethod, message);
        } catch (Throwable ignored) { }
    }

    public static final class PickerFragment extends Fragment {
        private static final int REQUEST = 0x4847;

        @Override public void onCreate(Bundle state) {
            super.onCreate(state);
            if (state != null) return;
            Intent intent = new Intent(Intent.ACTION_GET_CONTENT);
            intent.setType("image/*");
            intent.addCategory(Intent.CATEGORY_OPENABLE);
            intent.putExtra(Intent.EXTRA_MIME_TYPES, new String[] { "image/png", "image/jpeg", "image/webp" });
            try {
                startActivityForResult(Intent.createChooser(intent, "Graffiti"), REQUEST);
            } catch (Throwable t) {
                send("ERR:" + t.getMessage());
                close();
            }
        }

        @Override public void onActivityResult(int requestCode, int resultCode, Intent data) {
            if (requestCode != REQUEST) return;
            final Uri uri = (resultCode == Activity.RESULT_OK && data != null) ? data.getData() : null;
            final Activity activity = getActivity();
            close();
            if (uri == null || activity == null) { send("CANCEL"); return; }
            new Thread(new Runnable() {
                @Override public void run() {
                    try { send(process(activity, uri)); }
                    catch (Throwable t) { send("ERR:" + t.getMessage()); }
                }
            }).start();
        }

        private void close() {
            try { getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss(); } catch (Throwable ignored) { }
        }
    }

    static String process(Activity activity, Uri uri) throws Exception {
        BitmapFactory.Options bounds = new BitmapFactory.Options();
        bounds.inJustDecodeBounds = true;
        InputStream in = activity.getContentResolver().openInputStream(uri);
        BitmapFactory.decodeStream(in, null, bounds);
        in.close();
        if (bounds.outWidth <= 0 || bounds.outHeight <= 0) return "ERR:not an image";

        int sample = 1;
        while (Math.max(bounds.outWidth, bounds.outHeight) / (sample * 2) >= maxSide) sample *= 2;
        BitmapFactory.Options opts = new BitmapFactory.Options();
        opts.inSampleSize = sample;
        in = activity.getContentResolver().openInputStream(uri);
        Bitmap bmp = BitmapFactory.decodeStream(in, null, opts);
        in.close();
        if (bmp == null) return "ERR:decode failed";

        int rotation = exifRotation(activity, uri);
        float side = Math.max(bmp.getWidth(), bmp.getHeight());
        float scale = side > maxSide ? maxSide / side : 1f;
        if (rotation != 0 || scale < 1f) {
            Matrix m = new Matrix();
            m.postScale(scale, scale);
            if (rotation != 0) m.postRotate(rotation);
            Bitmap t = Bitmap.createBitmap(bmp, 0, 0, bmp.getWidth(), bmp.getHeight(), m, true);
            if (t != bmp) bmp.recycle();
            bmp = t;
        }

        byte[] bytes = encode(bmp, Bitmap.CompressFormat.PNG, 100);
        String ext = ".png";
        int quality = 92;
        while (bytes.length > maxBytes) {
            if (quality >= 60) {
                bytes = encode(bmp, Bitmap.CompressFormat.JPEG, quality);
                ext = ".jpg";
                quality -= 8;
            } else {
                Bitmap t = Bitmap.createScaledBitmap(bmp, Math.max(16, (int) (bmp.getWidth() * 0.8f)), Math.max(16, (int) (bmp.getHeight() * 0.8f)), true);
                bmp.recycle();
                bmp = t;
                quality = 84;
            }
        }
        bmp.recycle();

        File dir = new File(destFolder);
        if (!dir.exists()) dir.mkdirs();
        File out = new File(dir, "photo_" + System.currentTimeMillis() + ext);
        FileOutputStream fos = new FileOutputStream(out);
        fos.write(bytes);
        fos.close();
        return out.getAbsolutePath();
    }

    static byte[] encode(Bitmap bmp, Bitmap.CompressFormat format, int quality) {
        ByteArrayOutputStream os = new ByteArrayOutputStream();
        bmp.compress(format, quality, os);
        return os.toByteArray();
    }

    static int exifRotation(Activity activity, Uri uri) {
        if (Build.VERSION.SDK_INT < 24) return 0;
        try {
            InputStream in = activity.getContentResolver().openInputStream(uri);
            android.media.ExifInterface exif = new android.media.ExifInterface(in);
            int o = exif.getAttributeInt(android.media.ExifInterface.TAG_ORIENTATION, 1);
            in.close();
            if (o == 6) return 90;
            if (o == 3) return 180;
            if (o == 8) return 270;
        } catch (Throwable ignored) { }
        return 0;
    }

    static String fileFolder, fileObject, fileMethod, fileMime;

    public static void pickFile(final Activity activity, String folder, String gameObject, String method, String mime) {
        fileFolder = folder; fileObject = gameObject; fileMethod = method; fileMime = mime == null || mime.length() == 0 ? "*/*" : mime;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    activity.getFragmentManager().beginTransaction().add(new FilePickerFragment(), "hg_file_picker").commitAllowingStateLoss();
                } catch (Throwable t) {
                    sendFile("ERR:" + t.getMessage());
                }
            }
        });
    }

    static void sendFile(String message) {
        try {
            Class<?> unity = Class.forName("com.unity3d.player.UnityPlayer");
            unity.getMethod("UnitySendMessage", String.class, String.class, String.class)
                 .invoke(null, fileObject, fileMethod, message);
        } catch (Throwable ignored) { }
    }

    public static final class FilePickerFragment extends Fragment {
        private static final int REQUEST = 0x4848;

        @Override public void onCreate(Bundle state) {
            super.onCreate(state);
            if (state != null) return;
            Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
            intent.addCategory(Intent.CATEGORY_OPENABLE);
            intent.setType(fileMime);
            try {
                startActivityForResult(intent, REQUEST);
            } catch (Throwable t) {
                sendFile("ERR:" + t.getMessage());
                close();
            }
        }

        @Override public void onActivityResult(int requestCode, int resultCode, Intent data) {
            if (requestCode != REQUEST) return;
            final Uri uri = (resultCode == Activity.RESULT_OK && data != null) ? data.getData() : null;
            final Activity activity = getActivity();
            close();
            if (uri == null || activity == null) { sendFile("CANCEL"); return; }
            new Thread(new Runnable() {
                @Override public void run() {
                    try { sendFile(copy(activity, uri)); }
                    catch (Throwable t) { sendFile("ERR:" + t.getMessage()); }
                }
            }).start();
        }

        private void close() {
            try { getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss(); } catch (Throwable ignored) { }
        }
    }

    static String copy(Activity activity, Uri uri) throws Exception {
        String name = "mod_" + System.currentTimeMillis() + ".zip";
        android.database.Cursor c = null;
        try {
            c = activity.getContentResolver().query(uri, new String[] { android.provider.OpenableColumns.DISPLAY_NAME }, null, null, null);
            if (c != null && c.moveToFirst() && !c.isNull(0)) name = c.getString(0).replaceAll("[\\/:*?\"<>|]", "_");
        } catch (Throwable ignored) {
        } finally { if (c != null) c.close(); }
        File dir = new File(fileFolder);
        if (!dir.exists()) dir.mkdirs();
        File out = new File(dir, name);
        InputStream in = activity.getContentResolver().openInputStream(uri);
        FileOutputStream fos = new FileOutputStream(out);
        byte[] buf = new byte[65536];
        long total = 0;
        int n;
        while ((n = in.read(buf)) > 0) {
            total += n;
            if (total > 300L * 1024 * 1024) { fos.close(); in.close(); out.delete(); return "ERR:file too large"; }
            fos.write(buf, 0, n);
        }
        fos.close();
        in.close();
        return out.getAbsolutePath();
    }

    public static float requestHighestRefreshRate(final Activity activity) {
        try {
            Window window = activity.getWindow();
            Display display = window.getWindowManager().getDefaultDisplay();
            float current = display.getRefreshRate();
            if (Build.VERSION.SDK_INT < 23) return current;
            Display.Mode now = display.getMode();
            Display.Mode best = now;
            for (Display.Mode mode : display.getSupportedModes()) {
                if (mode.getPhysicalWidth() == now.getPhysicalWidth() && mode.getPhysicalHeight() == now.getPhysicalHeight()
                        && mode.getRefreshRate() > best.getRefreshRate() + 0.5f)
                    best = mode;
            }
            final int modeId = best.getModeId();
            final float rate = best.getRefreshRate();
            activity.runOnUiThread(new Runnable() {
                @Override public void run() {
                    try {
                        WindowManager.LayoutParams lp = activity.getWindow().getAttributes();
                        if (lp.preferredDisplayModeId != modeId) {
                            lp.preferredDisplayModeId = modeId;
                            if (Build.VERSION.SDK_INT >= 30) lp.preferredRefreshRate = rate;
                            activity.getWindow().setAttributes(lp);
                        }
                    } catch (Throwable ignored) { }
                }
            });
            return rate;
        } catch (Throwable t) {
            return 60f;
        }
    }
}
