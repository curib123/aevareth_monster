package com.aevareth.savepicker;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.*;
import com.unity3d.player.UnityPlayer;
import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;

/** Executes the production Activity. These adapters exercise control flow, not Android's framework. */
public final class PickerChecks {
    private static int assertions, failed;
    private static final byte[] DATA = "portable-save-test-bytes".getBytes(java.nio.charset.StandardCharsets.UTF_8);
    private interface Check { void run() throws Exception; }
    private static void check(boolean condition, String message) {
        assertions++; if (!condition) throw new AssertionError(message);
    }
    private static void run(String name, Check test) {
        try { test.run(); System.out.println("PASS " + name); }
        catch (Throwable error) { failed++; System.err.println("FAIL " + name + ": " + error); }
    }
    private static <T> T main(Callable<T> task) throws Exception {
        return Looper.getMainLooper().queue.submit(task).get(3, TimeUnit.SECONDS);
    }
    private static void main(Runnable task) throws Exception { main(() -> { task.run(); return null; }); }
    private static void idle() throws Exception { main(() -> { }); }
    private static Intent selected() { return new Intent("result").setData(Uri.parse("content://test/document")); }
    private static void destroy(SavePickerActivity activity) {
        try {
            java.lang.reflect.Method method = Activity.class.getDeclaredMethod("onDestroy"); method.setAccessible(true); method.invoke(activity);
        } catch (Exception error) { throw new RuntimeException(error); }
    }
    private static void saveState(SavePickerActivity activity, Bundle state) {
        try {
            java.lang.reflect.Method method = Activity.class.getDeclaredMethod("onSaveInstanceState", Bundle.class); method.setAccessible(true); method.invoke(activity, state);
        } catch (Exception error) { throw new RuntimeException(error); }
    }

    private static final class Fixture implements AutoCloseable {
        final Path directory = Files.createTempDirectory("aevareth-picker-check-");
        final SavePickerActivity activity = new SavePickerActivity();
        Fixture(String mode) throws Exception {
            UnityPlayer.messages.clear(); UnityPlayer.threads.clear(); UnityPlayer.rejectMessages = false;
            activity.cache = Files.createDirectory(directory.resolve("native-cache")).toFile();
            activity.intent = new Intent("test").putExtra("mode", mode).putExtra("requestId", "request-A")
                .putExtra("cacheDirectory", directory.toString());
            activity.resolver.opener = (access, cancellation) -> new ParcelFileDescriptor(new ByteArrayInputStream(DATA), new ByteArrayOutputStream());
        }
        void create() throws Exception { main(() -> activity.onCreate(null)); }
        void select() throws Exception { main(() -> activity.onActivityResult(7401, Activity.RESULT_OK, selected())); }
        void joined() throws Exception {
            // Source comparison before the fix has no worker field; its callback ran synchronously.
            try {
                java.lang.reflect.Field field = SavePickerActivity.class.getDeclaredField("worker"); field.setAccessible(true);
                Thread worker = (Thread) field.get(activity);
                if (worker != null) { worker.join(3000); check(!worker.isAlive(), "Transfer worker did not stop."); }
            } catch (NoSuchFieldException oldSource) { }
            idle();
        }
        long imports() throws IOException {
            try (java.util.stream.Stream<Path> files = Files.walk(directory)) {
                return files.filter(path -> path.getFileName().toString().startsWith("aevareth-import-")).count();
            }
        }
        String onlyMessage() {
            check(UnityPlayer.messages.size() == 1, "Expected exactly one callback: " + UnityPlayer.messages);
            check(UnityPlayer.threads.get(0) == Looper.getMainLooper().thread, "Completion ran off the main thread.");
            return UnityPlayer.messages.get(0);
        }
        @Override public void close() throws Exception {
            main(() -> destroy(activity)); joined(); UnityPlayer.rejectMessages = false;
            try (java.util.stream.Stream<Path> files = Files.walk(directory)) {
                files.sorted(Comparator.reverseOrder()).forEach(path -> { try { Files.deleteIfExists(path); } catch (IOException e) { throw new UncheckedIOException(e); } });
            }
        }
    }

    private static final class BlockingInput extends InputStream {
        final CountDownLatch entered = new CountDownLatch(1), released = new CountDownLatch(1);
        volatile boolean closed;
        @Override public int read() throws IOException { byte[] one = new byte[1]; return read(one, 0, 1); }
        @Override public int read(byte[] bytes, int start, int length) throws IOException {
            entered.countDown();
            try { if (!released.await(3, TimeUnit.SECONDS)) throw new IOException("Test read timed out"); }
            catch (InterruptedException e) { Thread.currentThread().interrupt(); throw new IOException("Canceled", e); }
            if (closed) throw new IOException("Closed");
            return -1;
        }
        @Override public void close() { closed = true; released.countDown(); }
    }

    private static void normalImportExport() throws Exception {
        try (Fixture f = new Fixture("import")) {
            f.create(); f.select(); f.joined();
            String result = f.onlyMessage();
            check(result.startsWith("request-A|import|"), "Import did not preserve its request ID.");
            Path imported = Path.of(result.substring("request-A|import|".length()));
            check(imported.getParent().equals(f.directory), "Java did not use the exact owned cache directory supplied by Unity.");
            check(Arrays.equals(DATA, Files.readAllBytes(imported)), "Import bytes changed.");
            check(f.imports() == 1, "Successful import must transfer exactly one owned file.");
            check(f.activity.resolver.openedOn != Looper.getMainLooper().thread, "Provider open ran on the UI thread.");
            main(() -> f.activity.onActivityResult(7401, Activity.RESULT_OK, selected())); f.joined();
            check(f.activity.resolver.opens == 1 && UnityPlayer.messages.size() == 1, "Duplicate result started another transfer.");
        }
        try (Fixture f = new Fixture("export")) {
            Path source = f.directory.resolve("source.aevsave"); Files.write(source, DATA);
            f.activity.intent.putExtra("source", source.toString());
            ByteArrayOutputStream destination = new ByteArrayOutputStream();
            f.activity.resolver.opener = (mode, signal) -> { check("wt".equals(mode), "Export must truncate its selected destination."); return new ParcelFileDescriptor(null, destination); };
            f.create(); f.select(); f.joined();
            check(f.onlyMessage().equals("request-A|export|ok"), "Export result was not correlated.");
            check(Arrays.equals(DATA, destination.toByteArray()), "Export bytes changed.");
            check(Arrays.equals(DATA, Files.readAllBytes(source)), "Export changed its source package.");
            check(f.activity.resolver.openedOn != Looper.getMainLooper().thread, "Export provider open ran on the UI thread.");
        }
    }

    private static void nonblockingAndCancelRead() throws Exception {
        try (Fixture f = new Fixture("import")) {
            BlockingInput input = new BlockingInput();
            f.activity.resolver.opener = (mode, signal) -> new ParcelFileDescriptor(input, null);
            f.create();
            Future<?> selected = Looper.getMainLooper().queue.submit(() -> f.activity.onActivityResult(7401, Activity.RESULT_OK, selected()));
            try {
                check(input.entered.await(2, TimeUnit.SECONDS), "Provider read did not begin.");
                selected.get(500, TimeUnit.MILLISECONDS);
                check(UnityPlayer.messages.isEmpty(), "A blocked read was reported as completed.");
                main(() -> f.activity.onBackPressed());
            } finally { input.close(); }
            f.joined();
            check(f.onlyMessage().equals("request-A|cancel|"), "Back did not cancel the original request exactly once.");
            check(input.closed && f.imports() == 0, "Canceled read left an open stream or temporary import.");
        }
    }

    private static void cancelOpen() throws Exception {
        try (Fixture f = new Fixture("import")) {
            CountDownLatch entered = new CountDownLatch(1), released = new CountDownLatch(1);
            f.activity.resolver.opener = (mode, signal) -> {
                signal.setOnCancelListener(released::countDown); entered.countDown();
                try { if (!released.await(2, TimeUnit.SECONDS)) throw new IOException("Open timed out"); }
                catch (InterruptedException e) { throw new IOException("Interrupted", e); }
                throw new IOException("Canceled open");
            };
            f.create();
            Future<?> selected = Looper.getMainLooper().queue.submit(() -> f.activity.onActivityResult(7401, Activity.RESULT_OK, selected()));
            try {
                check(entered.await(2, TimeUnit.SECONDS), "Provider open did not start."); selected.get(500, TimeUnit.MILLISECONDS);
                main(() -> destroy(f.activity));
            } finally { released.countDown(); }
            f.joined();
            check(f.onlyMessage().equals("request-A|cancel|"), "Destroyed activity did not cancel once.");
            check(f.imports() == 0, "Canceled provider open left an orphan import.");
        }
    }

    private static void failedCopiesCleanUp() throws Exception {
        for (int kind : new int[] { 1, 0, 2 }) {
            final int failure = kind;
            try (Fixture f = new Fixture("import")) {
                f.activity.resolver.opener = (mode, signal) -> {
                    if (failure == 0) throw new IOException("private/path/provider-open");
                    InputStream input = failure == 1 ? new ByteArrayInputStream(new byte[8 * 1024 * 1024 + 1]) : new InputStream() {
                        int reads;
                        public int read() throws IOException { throw new IOException("private/path/read"); }
                        public int read(byte[] bytes, int start, int length) throws IOException {
                            if (reads++ > 0) throw new IOException("private/path/read");
                            Arrays.fill(bytes, start, start + length, (byte) 1); return length;
                        }
                    };
                    return new ParcelFileDescriptor(input, null);
                };
                f.create(); f.select(); f.joined();
                check(f.imports() == 0, "A failed import left an orphan file (case " + kind + ").");
                check(f.onlyMessage().equals("request-A|error|The file operation failed."), "Error leaked provider details or lost correlation.");
            }
        }
        try (Fixture f = new Fixture("import")) {
            UnityPlayer.rejectMessages = true; f.create(); f.select(); f.joined();
            check(f.imports() == 0, "Undeliverable successful import leaked its temporary file.");
        }
    }

    private static void recreateWaiting() throws Exception {
        try (Fixture f = new Fixture("import")) {
            f.create(); Bundle saved = new Bundle();
            main(() -> { saveState(f.activity, saved); f.activity.changingConfigurations = true; destroy(f.activity); });
            check(UnityPlayer.messages.isEmpty(), "Rotation while waiting canceled the live picker.");
            SavePickerActivity replacement = new SavePickerActivity(); replacement.cache = f.activity.cache;
            replacement.intent = f.activity.intent; replacement.resolver = f.activity.resolver;
            main(() -> replacement.onCreate(saved));
            check(replacement.pickerStarts == 0, "Recreation opened a duplicate document picker.");
            main(() -> replacement.onActivityResult(7401, 0, null));
            check(f.onlyMessage().equals("request-A|cancel|"), "Recreated picker lost its request ID.");
            main(() -> destroy(replacement));
        }
    }

    private static void recreateTransferring() throws Exception {
        try (Fixture f = new Fixture("import")) {
            BlockingInput input = new BlockingInput();
            f.activity.resolver.opener = (mode, signal) -> new ParcelFileDescriptor(input, null);
            f.create(); f.select(); check(input.entered.await(2, TimeUnit.SECONDS), "Transfer did not begin.");
            Bundle saved = new Bundle();
            main(() -> { saveState(f.activity, saved); f.activity.changingConfigurations = true; destroy(f.activity); });
            f.joined();
            check(UnityPlayer.messages.isEmpty(), "Destroyed rotation source sent a second result.");
            SavePickerActivity replacement = new SavePickerActivity(); replacement.intent = f.activity.intent; replacement.cache = f.activity.cache;
            main(() -> replacement.onCreate(saved));
            check(replacement.pickerStarts == 0 && f.imports() == 0, "Interrupted rotation restarted work or leaked an import.");
            check(f.onlyMessage().equals("request-A|cancel|"), "Interrupted copy did not give a recoverable cancellation.");
            main(() -> destroy(replacement));
        }
    }

    private static void abandonQueuedSuccess() throws Exception {
        try (Fixture f = new Fixture("import")) {
            f.create();
            // Hold the main queue after dispatch, allowing success to queue behind destruction.
            main(() -> {
                f.activity.onActivityResult(7401, Activity.RESULT_OK, selected());
                try {
                    java.lang.reflect.Field field = SavePickerActivity.class.getDeclaredField("worker"); field.setAccessible(true);
                    Thread worker = (Thread) field.get(f.activity); worker.join(3000);
                } catch (Exception error) { throw new RuntimeException(error); }
                destroy(f.activity);
            });
            f.joined();
            check(f.onlyMessage().equals("request-A|cancel|"), "A queued late success escaped cancellation.");
            check(f.imports() == 0, "A queued abandoned import was not removed.");
        }
    }

    public static void main(String[] args) throws Exception {
        run("import/export preserve bytes, request identity and main-thread completion", PickerChecks::normalImportExport);
        run("blocked provider read keeps main thread responsive and cancels cleanly", PickerChecks::nonblockingAndCancelRead);
        run("provider open is cancellable off the main thread", PickerChecks::cancelOpen);
        run("overflow, open/read failures and undeliverable success delete temporary imports", PickerChecks::failedCopiesCleanUp);
        run("rotation while awaiting SAF retains the existing request", PickerChecks::recreateWaiting);
        run("rotation during copy cancels once and deletes partial import", PickerChecks::recreateTransferring);
        run("queued late success cannot escape destruction or leak its import", PickerChecks::abandonQueuedSuccess);
        System.out.println("Android picker host checks: " + assertions + " assertions; " + failed + " failed scenarios.");
        Looper.getMainLooper().queue.shutdownNow();
        if (failed != 0) System.exit(1);
    }
}
