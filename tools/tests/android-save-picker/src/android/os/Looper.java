package android.os;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
public final class Looper {
    private static final Looper MAIN = new Looper();
    public volatile Thread thread;
    public final ExecutorService queue = Executors.newSingleThreadExecutor(task -> {
        thread = new Thread(task, "PickerHostMain");
        thread.setDaemon(true);
        return thread;
    });
    public static Looper getMainLooper() { return MAIN; }
}
