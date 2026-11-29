package android.os;
public final class CancellationSignal {
    public volatile boolean canceled;
    private Runnable listener;
    public synchronized void cancel() { canceled = true; if (listener != null) listener.run(); }
    public synchronized void setOnCancelListener(Runnable listener) {
        this.listener = listener; if (canceled && listener != null) listener.run();
    }
}
