package android.os;
import java.util.HashMap;
public final class Bundle {
    private final HashMap<String, Boolean> values = new HashMap<>();
    public void putBoolean(String key, boolean value) { values.put(key, value); }
    public boolean getBoolean(String key, boolean fallback) { return values.getOrDefault(key, fallback); }
}
