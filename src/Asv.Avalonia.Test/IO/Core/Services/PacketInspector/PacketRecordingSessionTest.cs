using System.Text;
using Asv.Avalonia.IO;
using Asv.Common;
using Asv.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Asv.Avalonia.Test;

public class PacketRecordingSessionTest(ITestOutputHelper output)
{
    private static IProtocolFactory CreateFactory() =>
        Protocol.Create(builder => builder.Protocols.RegisterExampleProtocol());

    private static void Record(PacketRecordingSession recording, IProtocolMessage message) =>
        recording.Record("port", "endpoint", PacketDirection.Rx, DateTimeOffset.UnixEpoch, message);

    [Fact]
    public async Task Record_BinaryMessagesMutatedAfterRecording_PreservesWireBytesAndOrder()
    {
        // Arrange
        var stream = new MemoryStream();
        await using var recording = new PacketRecordingSession(
            CreateFactory(),
            PacketRecordingFormat.Binary,
            stream
        );
        var message = new ExampleMessage1 { Value1 = 1, Value3 = "first" };
        var expected = message
            .Serialize()
            .Concat(new ExampleMessage1 { Value1 = 2, Value3 = "second" }.Serialize())
            .ToArray();

        // Act
        Record(recording, message);
        message.Value1 = 2;
        message.Value3 = "second";
        Record(recording, message);
        await recording.StopAsync();
        Record(recording, new ExampleMessage1());

        // Assert
        Assert.Equal(expected, stream.ToArray());
        Assert.Equal(2, recording.MessagesWritten);
        Assert.Equal(expected.Length, recording.BytesWritten);
        Assert.False(recording.IsRecording);
        Assert.Null(recording.Error);
    }

    [Fact]
    public async Task Record_JsonLinesWithEmbeddedNewlines_PreservesCompleteMessagesAndEscapesNewlines()
    {
        // Arrange
        var stream = new MemoryStream();
        await using var recording = new PacketRecordingSession(
            CreateFactory(),
            PacketRecordingFormat.JsonLines,
            stream
        );
        var message = new ExampleMessage1 { Value3 = "Привет\nworld\r\n\"quoted\"" };

        // Act
        Record(recording, message);
        message.Value3 = "changed";
        recording.Record(
            "second-port",
            "second-endpoint",
            PacketDirection.Tx,
            DateTimeOffset.UnixEpoch,
            message
        );
        await recording.StopAsync();

        // Assert
        var data = stream.ToArray();
        Assert.False(data.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        var text = Encoding.UTF8.GetString(data);
        Assert.EndsWith("\n", text);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        var first = JObject.Parse(lines[0]);
        var second = JObject.Parse(lines[1]);
        Assert.Equal("RX", (string?)first["direction"]);
        Assert.Equal("TX", (string?)second["direction"]);
        Assert.Equal("second-port", (string?)second["port"]);
        Assert.Equal("second-endpoint", (string?)second["endpoint"]);
        Assert.Equal("example", (string?)first["protocol"]);
        Assert.Equal("Привет\nworld\r\n\"quoted\"", (string?)first["message"]?["Value3"]);
        Assert.Equal("changed", (string?)second["message"]?["Value3"]);
        Assert.Equal(2, recording.MessagesWritten);
        Assert.Null(recording.Error);
    }

    [Fact]
    public async Task Record_BinaryMessagesAcrossSessions_UsesOneStatefulEncoderPerSession()
    {
        // Arrange
        var created = 0;
        var factory = Protocol.Create(builder =>
        {
            builder.Protocols.RegisterExampleProtocol();
            builder.Protocols.RegisterEncoder(
                ExampleProtocol.Info,
                _ =>
                {
                    created++;
                    return new SequenceEncoder();
                }
            );
        });
        var stream = new MemoryStream();
        var next = new MemoryStream();

        // Act
        await using (
            var recording = new PacketRecordingSession(
                factory,
                PacketRecordingFormat.Binary,
                stream
            )
        )
        {
            Record(recording, new ExampleMessage1());
            Record(recording, new ExampleMessage2());
        }

        await using (
            var recording = new PacketRecordingSession(factory, PacketRecordingFormat.Binary, next)
        )
        {
            Record(recording, new ExampleMessage1());
        }

        // Assert
        Assert.Equal(new byte[] { 1, 2 }, stream.ToArray());
        Assert.Equal(new byte[] { 1 }, next.ToArray());
        Assert.Equal(2, created);
    }

    [Fact]
    public async Task Record_DiskWriteFails_StopsRecordingAndExposesError()
    {
        // Arrange
        var stream = new FailingStream();
        await using var recording = new PacketRecordingSession(
            CreateFactory(),
            PacketRecordingFormat.Binary,
            stream
        );

        // Act
        Record(recording, new ExampleMessage1());
        await recording.StopAsync();

        // Assert
        Assert.IsType<IOException>(recording.Error);
        Assert.False(recording.IsRecording);
        Assert.Equal(0, recording.MessagesWritten);
        Assert.True(stream.Closed);
    }

    [Fact]
    public async Task Record_BlockedWriterOverflowsQueue_StopsRecordingAndDrainsAcceptedMessages()
    {
        // Arrange
        var stream = new BlockedStream();
        var recording = new PacketRecordingSession(
            CreateFactory(),
            PacketRecordingFormat.Binary,
            stream
        );
        Exception? recordingError;
        bool isRecordingAfterOverflow;

        // Act
        try
        {
            Record(recording, new ExampleMessage1());
            output.WriteLine("Waiting for the writer to start.");
            await stream.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
            output.WriteLine("Writer started and is blocked on the release gate.");

            for (var i = 0; i < 4097; i++)
            {
                Record(recording, new ExampleMessage1());
            }
            recordingError = recording.Error;
            isRecordingAfterOverflow = recording.IsRecording;
            output.WriteLine("Queue overflow observed; starting cleanup.");
        }
        finally
        {
            stream.Release.TrySetResult();
            output.WriteLine("Release gate signalled; waiting for the writer to stop.");
            // Cleanup must still observe the writer after test cancellation.
            await recording.StopAsync();
            output.WriteLine("Writer stopped and stream disposal completed.");
        }

        // Assert
        Assert.IsType<IOException>(recordingError);
        Assert.False(isRecordingAfterOverflow);
        Assert.Equal(4097, recording.MessagesWritten);
    }

    [Fact]
    public async Task Record_ConcurrentMessages_ProducesCompleteJsonLinesWithoutInterleaving()
    {
        // Arrange
        var stream = new MemoryStream();
        await using var recording = new PacketRecordingSession(
            CreateFactory(),
            PacketRecordingFormat.JsonLines,
            stream
        );

        // Act
        Parallel.For(0, 100, value => Record(recording, new ExampleMessage1 { Value1 = value }));
        await recording.StopAsync();

        // Assert
        var lines = Encoding
            .UTF8.GetString(stream.ToArray())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(100, lines.Length);
        Assert.Equal(
            Enumerable.Range(0, 100),
            lines.Select(line => (int)JObject.Parse(line)["message"]!["Value1"]!).Order()
        );
        Assert.Null(recording.Error);
    }

    [Fact]
    public async Task Record_SerializationFails_StopsRecordingAndReleasesStream()
    {
        // Arrange
        var factory = Protocol.Create(builder =>
        {
            builder.Protocols.RegisterExampleProtocol();
            builder.Protocols.RegisterEncoder(ExampleProtocol.Info, _ => new FailingEncoder());
        });
        var stream = new MemoryStream();
        await using var recording = new PacketRecordingSession(
            factory,
            PacketRecordingFormat.Binary,
            stream
        );

        // Act
        Record(recording, new ExampleMessage1());
        await recording.StopAsync();

        // Assert
        Assert.IsType<InvalidDataException>(recording.Error);
        Assert.Empty(stream.ToArray());
        Assert.False(recording.IsRecording);
        Assert.False(stream.CanWrite);
    }

    private sealed class FailingEncoder : IProtocolEncoder
    {
        public int GetMaxByteSize(IProtocolMessage message) => 1;

        public int Encode(IProtocolMessage message, Span<byte> destination) =>
            throw new InvalidDataException("cannot encode");
    }

    private sealed class SequenceEncoder : IProtocolEncoder
    {
        private byte _sequence;

        public int GetMaxByteSize(IProtocolMessage message) => 4;

        public int Encode(IProtocolMessage message, Span<byte> destination)
        {
            destination[0] = ++_sequence;
            return 1;
        }
    }

    private sealed class FailingStream : MemoryStream
    {
        public bool Closed { get; private set; }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromException(new IOException("disk full"));

        protected override void Dispose(bool disposing)
        {
            Closed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class BlockedStream : MemoryStream
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            Started.TrySetResult();
            await Release.Task.ConfigureAwait(false);
        }
    }
}
