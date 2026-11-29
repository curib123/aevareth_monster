package android.content;
import android.app.Activity;
import android.net.Uri;
import java.util.HashMap;
public final class Intent {
    public static final String ACTION_OPEN_DOCUMENT = "open", ACTION_CREATE_DOCUMENT = "create";
    public static final String CATEGORY_OPENABLE = "openable", EXTRA_TITLE = "title";
    private final HashMap<String, String> extras = new HashMap<>();
    private Uri data;
    public Intent(String action) { }
    public Intent(Activity activity, Class<?> type) { }
    public Intent putExtra(String name, String value) { extras.put(name, value); return this; }
    public String getStringExtra(String name) { return extras.get(name); }
    public Intent setType(String type) { return this; }
    public Intent addCategory(String category) { return this; }
    public Intent setData(Uri data) { this.data = data; return this; }
    public Uri getData() { return data; }
}
