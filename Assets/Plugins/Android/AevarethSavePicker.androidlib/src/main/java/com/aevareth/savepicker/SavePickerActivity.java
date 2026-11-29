package com.aevareth.savepicker;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.CancellationSignal;
import android.os.Handler;
import android.os.Looper;
import android.os.ParcelFileDescriptor;
import android.util.Log;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/** Isolated SAF document-picker activity. All transfers happen through content URIs. */
public final class SavePickerActivity extends Activity {
    private static final int PICK_DOCUMENT = 7401;
    private static final int MAX_BYTES = 8 * 1024 * 1024;
    private static final String TAG = "AevarethSavePicker";
    private static final String TRANSFERRING = "aevareth.transferring";
    private final Handler main = new Handler(Looper.getMainLooper());
    private final CancellationSignal cancellation = new CancellationSignal();
    private final Object documentLock = new Object();
    private String mode, source, requestId, cacheDirectory;
    private Thread worker;
    private ParcelFileDescriptor document;
    private volatile boolean abandoned;
    private boolean transferring, completed;

    public static void launch(String mode, String source, String name, String requestId, String cacheDirectory) {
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
        intent.putExtra("requestId", requestId);
        intent.putExtra("cacheDirectory", cacheDirectory);
        unity.startActivity(intent);
    }

    @Override protected void onCreate(Bundle bundle) {
        super.onCreate(bundle);
        mode = getIntent().getStringExtra("mode");
        source = getIntent().getStringExtra("source");
        requestId = getIntent().getStringExtra("requestId");
        cacheDirectory = getIntent().getStringExtra("cacheDirectory");
        String name = getIntent().getStringExtra("name");
        // The system delivers the existing picker result to a recreated activity. Do not open
        // a second picker. A transfer interrupted by recreation is canceled and cleaned up.
        if (bundle != null) {
            if (bundle.getBoolean(TRANSFERRING, false)) complete("cancel|", null);
            return;
        }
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
        } catch (Exception e) { complete("error|" + safeMessage(e), null); }
    }

    @Override protected void onActivityResult(int code, int status, Intent result) {
        super.onActivityResult(code, status, result);
        if (code != PICK_DOCUMENT || completed || transferring) return;
        if (status != RESULT_OK || result == null || result.getData() == null) {
            complete("cancel|", null);
            return;
        }
        final Uri uri = result.getData();
        transferring = true;
        worker = new Thread(() -> transferDocument(uri), "AevarethSaveTransfer");
        worker.start();
    }

    private void transferDocument(Uri uri) {
        File target = null;
        try {
            checkCanceled();
            if ("import".equals(mode)) {
                target = File.createTempFile("aevareth-import-", ".aevsave", new File(cacheDirectory));
                try (InputStream input = new ParcelFileDescriptor.AutoCloseInputStream(openDocument(uri, "r"));
                     OutputStream output = new FileOutputStream(target)) {
                    transfer(input, output);
                }
                checkCanceled();
                final File ready = target;
                if (main.post(() -> complete("import|" + ready.getAbsolutePath(), ready))) target = null;
            } else {
                File file = new File(source);
                if (!file.isFile() || file.length() > MAX_BYTES)
                    throw new IllegalArgumentException("Export file is missing or exceeds size limit.");
                try (InputStream input = new FileInputStream(file);
                     OutputStream output = new ParcelFileDescriptor.AutoCloseOutputStream(openDocument(uri, "wt"))) {
                    transfer(input, output);
                }
                checkCanceled();
                main.post(() -> complete("export|ok", null));
            }
        } catch (Exception e) {
            if (!abandoned) {
                Log.e(TAG, "File transfer failed", e);
                main.post(() -> complete("error|" + safeMessage(e), null));
            }
        } finally {
            closeDocument();
            deleteImport(target);
        }
    }

    private ParcelFileDescriptor openDocument(Uri uri, String access) throws IOException {
        ParcelFileDescriptor opened = getContentResolver().openFileDescriptor(uri, access, cancellation);
        if (opened == null) throw new IOException("The document could not be opened.");
        synchronized (documentLock) {
            if (abandoned) { opened.close(); throw new IOException("Transfer canceled."); }
            document = opened;
        }
        return opened;
    }

    private void transfer(InputStream input, OutputStream output) throws IOException {
        byte[] buffer = new byte[8192];
        int read, length = 0;
        while (true) {
            checkCanceled();
            read = input.read(buffer);
            if (read == -1) break;
            length += read;
            if (length > MAX_BYTES) throw new IOException("Save file exceeds 8 MB.");
            output.write(buffer, 0, read);
        }
        checkCanceled();
        output.flush();
    }

    private void checkCanceled() throws IOException {
        if (abandoned || Thread.currentThread().isInterrupted()) throw new IOException("Transfer canceled.");
    }

    private void closeDocument() {
        ParcelFileDescriptor opened;
        synchronized (documentLock) { opened = document; document = null; }
        if (opened != null) try { opened.close(); } catch (IOException ignored) { }
    }

    private static void deleteImport(File file) {
        if (file != null && file.exists() && !file.delete()) Log.w(TAG, "An abandoned import could not be removed yet.");
    }

    private static String safeMessage(Exception e) {
        // Exception text can contain private file paths; never forward it to the game.
        return "The file operation failed.";
    }

    private void complete(String outcome, File imported) {
        if (completed || abandoned) { deleteImport(imported); return; }
        completed = true;
        if (!send(outcome)) deleteImport(imported);
        finish();
    }

    private boolean send(String outcome) {
        try {
            Class<?> cls = Class.forName("com.unity3d.player.UnityPlayer");
            cls.getMethod("UnitySendMessage", String.class, String.class, String.class)
                .invoke(null, "AevarethSavePicker", "OnPickerResult", requestId + "|" + outcome);
            return true;
        } catch (Exception e) {
            Log.e(TAG, "Failed to send file-picker result to Unity.", e);
            return false;
        }
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        state.putBoolean(TRANSFERRING, transferring);
        super.onSaveInstanceState(state);
    }

    @Override public void onBackPressed() {
        abandonTransfer();
        if (!completed) { completed = true; send("cancel|"); }
        finish();
    }

    private void abandonTransfer() {
        abandoned = true;
        cancellation.cancel();
        closeDocument();
        if (worker != null) worker.interrupt();
    }

    @Override protected void onDestroy() {
        abandonTransfer();
        if (!completed && !isChangingConfigurations()) { completed = true; send("cancel|"); }
        super.onDestroy();
    }
}
