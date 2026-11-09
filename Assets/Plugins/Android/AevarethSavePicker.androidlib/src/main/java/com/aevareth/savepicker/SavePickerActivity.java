package com.aevareth.savepicker;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;
import android.util.Log;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Isolated SAF document-picker activity. All transfers happen through content URIs. */
public final class SavePickerActivity extends Activity {
    private static final int PICK_DOCUMENT = 7401;
    private static final int MAX_BYTES = 8 * 1024 * 1024;
    private static final String TAG = "AevarethSavePicker";
    private String mode;
    private String source;

    public static void launch(String mode, String source, String name) {
        Activity unity;
        try {
            Class<?> cls = Class.forName("com.unity3d.player.UnityPlayer");
            unity = (Activity) cls.getField("currentActivity").get(null);
        } catch (Exception e) {
            throw new IllegalStateException("Unable to obtain the Unity activity.", e);
        }
        if (unity == null) throw new IllegalStateException("Unity activity is unavailable.");
        Intent intent = new Intent(unity, SavePickerActivity.class);
        intent.putExtra("mode", mode);
        intent.putExtra("source", source);
        intent.putExtra("name", name);
        unity.startActivity(intent);
    }

    @Override protected void onCreate(Bundle bundle) {
        super.onCreate(bundle);
        mode = getIntent().getStringExtra("mode");
        source = getIntent().getStringExtra("source");
        String name = getIntent().getStringExtra("name");
        try {
            Intent request;
            if ("import".equals(mode)) {
                request = new Intent(Intent.ACTION_OPEN_DOCUMENT);
                request.setType("*/*");
                request.addCategory(Intent.CATEGORY_OPENABLE);
            } else if ("export".equals(mode)) {
                request = new Intent(Intent.ACTION_CREATE_DOCUMENT);
                request.setType("application/octet-stream");
                request.addCategory(Intent.CATEGORY_OPENABLE);
                request.putExtra(Intent.EXTRA_TITLE, name);
            } else throw new IllegalArgumentException("Unknown file action.");
            startActivityForResult(request, PICK_DOCUMENT);
        } catch (Exception e) { finishWith("error|" + safeMessage(e)); }
    }

    @Override protected void onActivityResult(int code, int status, Intent result) {
        super.onActivityResult(code, status, result);
        if (code != PICK_DOCUMENT) return;
        if (status != RESULT_OK || result == null || result.getData() == null) {
            finishWith("cancel|");
            return;
        }
        Uri uri = result.getData();
        try {
            if ("import".equals(mode)) {
                File target = new File(getCacheDir(), "aevareth-import-" + System.nanoTime() + ".aevsave");
                try (InputStream input = getContentResolver().openInputStream(uri);
                     OutputStream output = new FileOutputStream(target)) {
                    if (input == null) throw new IllegalStateException("Could not read the selected file.");
                    transfer(input, output);
                }
                finishWith("import|" + target.getAbsolutePath());
            } else {
                File file = new File(source);
                if (!file.isFile() || file.length() > MAX_BYTES)
                    throw new IllegalArgumentException("Export file is missing or exceeds size limit.");
                try (InputStream input = new FileInputStream(file);
                     OutputStream output = getContentResolver().openOutputStream(uri, "w")) {
                    if (output == null) throw new IllegalStateException("Could not write the destination file.");
                    transfer(input, output);
                }
                finishWith("export|ok");
            }
        } catch (Exception e) {
            Log.e(TAG, "File transfer failed", e);
            finishWith("error|" + safeMessage(e));
        }
    }

    private static void transfer(InputStream input, OutputStream output) throws java.io.IOException {
        byte[] buffer = new byte[8192];
        int read, length = 0;
        while ((read = input.read(buffer)) != -1) {
            length += read;
            if (length > MAX_BYTES) throw new java.io.IOException("Save file exceeds 8 MB.");
            output.write(buffer, 0, read);
        }
        output.flush();
    }

    private static String safeMessage(Exception e) {
        // Exception text can contain private file paths; never forward it to the game.
        return "The file operation failed.";
    }

    private void finishWith(String outcome) {
        try {
            Class<?> cls = Class.forName("com.unity3d.player.UnityPlayer");
            cls.getMethod("UnitySendMessage", String.class, String.class, String.class)
                .invoke(null, "AevarethSavePicker", "OnPickerResult", outcome);
        } catch (Exception e) {
            Log.e(TAG, "Failed to send file-picker result to Unity.", e);
        }
        finish();
    }
}
