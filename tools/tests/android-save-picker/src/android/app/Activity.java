package android.app;
import android.content.*;
import android.os.Bundle;
import java.io.File;
public class Activity {
    public static final int RESULT_OK = -1;
    public Intent intent;
    public ContentResolver resolver = new ContentResolver();
    public File cache;
    public boolean changingConfigurations;
    public int pickerStarts, finishes;
    public Intent launched;
    public Intent getIntent() { return intent; }
    public File getCacheDir() { return cache; }
    public ContentResolver getContentResolver() { return resolver; }
    public void startActivity(Intent intent) { launched = intent; }
    public void startActivityForResult(Intent intent, int code) { pickerStarts++; }
    public void finish() { finishes++; }
    public boolean isChangingConfigurations() { return changingConfigurations; }
    protected void onCreate(Bundle bundle) { }
    protected void onActivityResult(int code, int status, Intent result) { }
    protected void onSaveInstanceState(Bundle state) { }
    public void onBackPressed() { }
    protected void onDestroy() { }
}
