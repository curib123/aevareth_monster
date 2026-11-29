package android.os;
import java.io.*;
public final class ParcelFileDescriptor implements Closeable {
    public final InputStream input;
    public final OutputStream output;
    public volatile boolean closed;
    public ParcelFileDescriptor(InputStream input, OutputStream output) { this.input = input; this.output = output; }
    @Override public synchronized void close() throws IOException {
        if (closed) return;
        closed = true;
        try { if (input != null) input.close(); } finally { if (output != null) output.close(); }
    }
    public static final class AutoCloseInputStream extends FilterInputStream {
        private final ParcelFileDescriptor descriptor;
        public AutoCloseInputStream(ParcelFileDescriptor descriptor) { super(descriptor.input); this.descriptor = descriptor; }
        @Override public void close() throws IOException { descriptor.close(); }
    }
    public static final class AutoCloseOutputStream extends FilterOutputStream {
        private final ParcelFileDescriptor descriptor;
        public AutoCloseOutputStream(ParcelFileDescriptor descriptor) { super(descriptor.output); this.descriptor = descriptor; }
        @Override public void write(byte[] bytes, int start, int length) throws IOException { out.write(bytes, start, length); }
        @Override public void close() throws IOException { descriptor.close(); }
    }
}
