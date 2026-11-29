package android.content;
import android.net.Uri;
import android.os.CancellationSignal;
import android.os.ParcelFileDescriptor;
import java.io.*;
public final class ContentResolver {
    public interface Opener { ParcelFileDescriptor open(String mode, CancellationSignal signal) throws IOException; }
    public Opener opener;
    public volatile Thread openedOn;
    public volatile int opens;
    public ParcelFileDescriptor openFileDescriptor(Uri uri, String mode, CancellationSignal signal) throws IOException {
        openedOn = Thread.currentThread(); opens++; return opener.open(mode, signal);
    }
    // Retained only so --source can compile the pre-fix implementation for a red comparison.
    public InputStream openInputStream(Uri uri) throws IOException { return openFileDescriptor(uri, "r", new CancellationSignal()).input; }
    public OutputStream openOutputStream(Uri uri, String mode) throws IOException { return openFileDescriptor(uri, mode, new CancellationSignal()).output; }
}
