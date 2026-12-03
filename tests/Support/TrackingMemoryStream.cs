namespace InXeLaTeXbot.Tests.Support;

internal sealed class TrackingMemoryStream : MemoryStream {
    public Boolean Disposed { get; private set; }

    protected override void Dispose(Boolean disposing) {
        this.Disposed = true;
        base.Dispose(disposing);
    }
}
