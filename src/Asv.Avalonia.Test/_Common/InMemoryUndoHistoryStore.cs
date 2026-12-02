using System.Buffers;
using Asv.Modeling;

namespace Asv.Avalonia.Test;

internal sealed class InMemoryUndoHistoryStore : IUndoHistoryStore
{
    private sealed class Snapshot(NavPath path, string changeId) : IUndoSnapshot
    {
        public NavPath Path { get; } = path;
        public string ChangeId { get; } = changeId;
        public Ulid DataRefId { get; } = Ulid.NewUlid();
        public byte[] Data { get; set; } = [];
    }

    public void Dispose() { }

    public void LoadUndoRedo(Action<IUndoSnapshot> addUndo, Action<IUndoSnapshot> addRedo) { }

    public void SaveUndoRedo(IEnumerable<IUndoSnapshot> undo, IEnumerable<IUndoSnapshot> redo) { }

    public IUndoSnapshot CreateSnapshot(NavPath path, string changeId) =>
        new Snapshot(path, changeId);

    public void SaveChange(IUndoSnapshot snapshot, IUndoChange undoChange)
    {
        var writer = new ArrayBufferWriter<byte>();
        undoChange.Serialize(writer);
        ((Snapshot)snapshot).Data = writer.WrittenSpan.ToArray();
    }

    public void LoadChange(IUndoSnapshot snapshot, IUndoChange undoChange) =>
        undoChange.Deserialize(new ReadOnlySequence<byte>(((Snapshot)snapshot).Data));
}
