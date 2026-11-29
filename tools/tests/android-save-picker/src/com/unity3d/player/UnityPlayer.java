package com.unity3d.player;
import android.app.Activity;
import java.util.List;
import java.util.concurrent.CopyOnWriteArrayList;
public final class UnityPlayer {
    public static Activity currentActivity;
    public static volatile boolean rejectMessages;
    public static final List<String> messages = new CopyOnWriteArrayList<>();
    public static final List<Thread> threads = new CopyOnWriteArrayList<>();
    public static void UnitySendMessage(String target, String method, String value) {
        if (rejectMessages) throw new IllegalStateException("Unity is unavailable");
        messages.add(value); threads.add(Thread.currentThread());
    }
}
