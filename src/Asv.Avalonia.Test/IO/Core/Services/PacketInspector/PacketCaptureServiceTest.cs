using System.Collections.Immutable;
using System.Reflection;
using Asv.Avalonia.IO;
using Asv.Common;
using Asv.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using R3;
using Xunit;

namespace Asv.Avalonia.Test;

public class PacketCaptureServiceTest(ITestOutputHelper output)
{
    [Fact]
    public void Capture_MessageMutatedAfterReception_IdentifiesDeviceAndPreservesFieldValues()
    {
        // Arrange
        using var fixture = new Fixture();
        var device = new TestDeviceId("device-1");
        var calls = 0;
        fixture.Identify = _ =>
        {
            calls++;
            return device;
        };
        using var capture = fixture.CreateCapture();
        var message = new ExampleMessage1 { Value1 = 2, Value3 = "before" };

        // Act
        fixture.Rx.OnNext(message);
        message.Value1 = 3;
        message.Value3 = "after";
        fixture.Tx.OnNext(message);

        var state = capture.Read();

        // Assert
        Assert.Equal(2, state.Packets.Count);
        Assert.Equal(2, calls);
        var rx = state.Packets[0];
        Assert.Equal(device, rx.Key.DeviceId);
        Assert.Equal("endpoint", rx.Endpoint);
        Assert.Equal("port", rx.Key.PortId);
        Assert.Equal(PacketDirection.Rx, rx.Key.Direction);
        Assert.Equal(PacketDirection.Tx, state.Packets[1].Key.Direction);
        var fields = Assert.Single(rx.Fields).Children;
        Assert.Equal("2", fields.Single(x => x.Name == "Value1").Value);
        Assert.Equal("Value1", fields.Single(x => x.Name == "Value1").Definition?.Name);
        Assert.IsType<Int32Type>(fields.Single(x => x.Name == "Value1").DataType);
        Assert.Equal(2d, fields.Single(x => x.Name == "Value1").NumericValue);
        Assert.Null(fields.Single(x => x.Name == "Value3").NumericValue);
        Assert.Equal("before", fields.Single(x => x.Name == "Value3").Value);
        Assert.Equal(
            "after",
            Assert.Single(state.Packets[1].Fields).Children.Single(x => x.Name == "Value3").Value
        );
        Assert.Equal(
            new[] { "[0]", "[1]" },
            fields.Single(x => x.Name == "Value5").Children.Select(x => x.Name)
        );
        var nested = fields.Single(x => x.Name == "Value6").Children[0];
        Assert.Equal("struct", nested.Type);
        Assert.Equal("Field1", nested.Children[0].Name);
        Assert.Equal(0, state.Errors);
    }

    [Fact]
    public void Capture_UnknownDeviceAndOverflow_PreservesNewestPackets()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture(2);

        // Act
        for (var i = 0; i < 3; i++)
        {
            fixture.Rx.OnNext(new ExampleMessage1 { Value1 = i });
        }

        var stateAfterOverflow = capture.Read();
        capture.Clear();
        var stateAfterClear = capture.Read();
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterNextMessage = capture.Read();

        // Assert
        Assert.Equal(new long[] { 2, 3 }, stateAfterOverflow.Packets.Select(x => x.Sequence));
        Assert.All(stateAfterOverflow.Packets, x => Assert.Null(x.Key.DeviceId));
        Assert.Equal(1, stateAfterOverflow.Evicted);
        Assert.Empty(stateAfterClear.Packets);
        Assert.Equal(0, stateAfterClear.Evicted);
        Assert.Equal(4, Assert.Single(stateAfterNextMessage.Packets).Sequence);
    }

    [Fact]
    public void Capture_EndpointRemovedAndReadded_DoesNotDuplicateSubscriptions()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();

        // Act
        fixture.EndpointAdded.OnNext(fixture.Endpoint);
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterDuplicateAdd = capture.Read();

        fixture.EndpointRemoved.OnNext(fixture.Endpoint);
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterRemoval = capture.Read();

        fixture.EndpointAdded.OnNext(fixture.Endpoint);
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterReadd = capture.Read();

        capture.Dispose();
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterDispose = capture.Read();

        // Assert
        Assert.Single(stateAfterDuplicateAdd.Packets);
        Assert.Single(stateAfterRemoval.Packets);
        Assert.Empty(stateAfterRemoval.Sources);
        Assert.Equal(2, stateAfterReadd.Packets.Count);
        Assert.Empty(stateAfterDispose.Packets);
    }

    [Fact]
    public void Capture_IdentificationFailure_RetainsUnknownPacketAndContinues()
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.Identify = _ => throw new InvalidOperationException("identity failure");
        using var capture = fixture.CreateCapture();

        // Act
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterFirstMessage = capture.Read();
        fixture.Rx.OnNext(new ExampleMessage1());
        var stateAfterSecondMessage = capture.Read();

        // Assert
        Assert.Null(Assert.Single(stateAfterFirstMessage.Packets).Key.DeviceId);
        Assert.Equal("identity failure", stateAfterFirstMessage.Packets[0].InspectionError);
        Assert.Equal(1, stateAfterFirstMessage.Errors);
        Assert.Equal(2, stateAfterSecondMessage.Packets.Count);
    }

    [Fact]
    public void Capture_ByteLimit_DropsOversizedPacket()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture(bytes: 1024);

        // Act
        fixture.Rx.OnNext(new ExampleMessage1 { Value3 = new string('x', 4000) });

        // Assert
        Assert.Empty(capture.Read().Packets);
        Assert.Equal(1, capture.Read().Evicted);
    }

    [Fact]
    public void Read_DiscoveredSources_ReturnsNamesAndDescriptionsWithOriginalIds()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();

        // Act
        var state = capture.Read();

        // Assert
        var port = Assert.Single(state.Ports);
        Assert.Equal("port", port.Id);
        Assert.Equal(fixture.PortDisplayName, port.DisplayName);
        Assert.Equal(fixture.PortDescription, port.Description);
        var source = Assert.Single(state.Sources);
        Assert.Equal("port", source.PortId);
        Assert.Equal("endpoint", source.EndpointId);
        Assert.Equal(fixture.PortDisplayName, source.PortName);
        Assert.Equal(fixture.PortDescription, source.PortDescription);
        Assert.Equal(fixture.EndpointDisplayName, source.EndpointName);
        Assert.Equal(fixture.EndpointDescription, source.EndpointDescription);
    }

    [Fact]
    public void Capture_SourceRemoved_RetainsPresentationInHistory()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();
        fixture.Rx.OnNext(new ExampleMessage1());

        // Act
        fixture.EndpointRemoved.OnNext(fixture.Endpoint);
        fixture.PortRemoved.OnNext(fixture.Port);

        var state = capture.Read();

        // Assert
        Assert.Empty(state.Sources);
        Assert.Empty(state.Ports);
        var packet = Assert.Single(state.Packets);
        Assert.Equal("port", packet.Key.PortId);
        Assert.Equal("endpoint", packet.Endpoint);
        Assert.Equal(fixture.PortDisplayName, packet.PortName);
        Assert.Equal(fixture.PortDescription, packet.PortDescription);
        Assert.Equal(fixture.EndpointDisplayName, packet.EndpointName);
        Assert.Equal(fixture.EndpointDescription, packet.EndpointDescription);
    }

    [Fact]
    public void Read_SourcesRenamed_UpdatesPresentationAndPreservesPacketMetadata()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();
        fixture.Rx.OnNext(new ExampleMessage1());

        // Act
        fixture.PortDisplayName = "Renamed port";
        fixture.PortDescription = "Updated port details";
        fixture.EndpointDisplayName = "Renamed endpoint";
        fixture.EndpointDescription = "Updated endpoint details";
        var state = capture.Read();

        // Assert
        Assert.Equal("Renamed port", Assert.Single(state.Ports).DisplayName);
        var source = Assert.Single(state.Sources);
        Assert.Equal("Renamed port", source.PortName);
        Assert.Equal("Updated port details", source.PortDescription);
        Assert.Equal("Renamed endpoint", source.EndpointName);
        Assert.Equal("Updated endpoint details", source.EndpointDescription);
        Assert.Equal("port", source.PortId);
        Assert.Equal("endpoint", source.EndpointId);
        var packet = Assert.Single(state.Packets);
        Assert.Equal("TCP · localhost:1234", packet.PortName);
        Assert.Equal("127.0.0.1:5678", packet.EndpointName);
    }

    [Fact]
    public void Capture_UnknownSourceLaterIdentified_PreservesSeparateSourceGroups()
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.SourceAddress = message => new DeviceAddress(
            "example",
            ((ExampleMessageBase)message).SenderId.ToString()
        );
        using var capture = fixture.CreateCapture();

        // Act
        fixture.Rx.OnNext(new ExampleMessage1 { SenderId = 1 });
        fixture.Rx.OnNext(new ExampleMessage1 { SenderId = 2 });
        fixture.Identify = _ => new TestDeviceId("device-1");
        fixture.Rx.OnNext(new ExampleMessage1 { SenderId = 1 });

        var packets = capture.Read().Packets;

        // Assert
        Assert.Equal("example/1", packets[0].Device);
        Assert.Null(packets[0].Key.DeviceId);
        Assert.NotNull(packets[2].Key.DeviceId);
        Assert.Equal(packets[0].Key, packets[2].Key);
        Assert.NotEqual(packets[0].Key, packets[1].Key);
        Assert.Equal(2, packets.GroupBy(x => x.Key).Count());
        Assert.Equal(0, capture.Read().Errors);
    }

    [Fact]
    public void Capture_SourceExtractionFails_RetainsFieldsAndReportsError()
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.SourceAddress = _ => throw new InvalidOperationException("source failure");
        using var capture = fixture.CreateCapture();

        // Act
        fixture.Rx.OnNext(new ExampleMessage1());

        var state = capture.Read();

        // Assert
        var packet = Assert.Single(state.Packets);
        Assert.Null(packet.Key.SourceAddress);
        Assert.NotEmpty(packet.Fields);
        Assert.Equal("source failure", packet.InspectionError);
        Assert.Equal(1, state.Errors);
    }

    [Fact]
    public async Task Recording_HistoryEvictedAndCleared_CapturesOnlyMessagesReceivedWhileAttached()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture(1);
        fixture.Rx.OnNext(new ExampleMessage1 { Value1 = 99 });
        var stream = new MemoryStream();
        var factory = Protocol.Create(builder => builder.Protocols.RegisterExampleProtocol());
        await using var recording = new PacketRecordingSession(
            factory,
            PacketRecordingFormat.Binary,
            stream
        );
        capture.AttachRecording(recording);
        var first = new ExampleMessage1 { Value1 = 1 };
        var second = new ExampleMessage1 { Value1 = 2 };
        var third = new ExampleMessage1 { Value1 = 3 };

        // Act
        fixture.Rx.OnNext(first);
        fixture.Tx.OnNext(second);
        capture.Clear();
        fixture.Rx.OnNext(third);
        capture.DetachRecording(recording);
        await recording.StopAsync();
        fixture.Rx.OnNext(new ExampleMessage1 { Value1 = 100 });

        // Assert
        Assert.Equal(
            first.Serialize().Concat(second.Serialize()).Concat(third.Serialize()),
            stream.ToArray()
        );
        Assert.Equal(3, recording.MessagesWritten);
        Assert.Null(recording.Error);
    }

    [Fact]
    public async Task DisposeAsync_RecordingAttached_DrainsMessagesAndClosesStream()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();
        var stream = new MemoryStream();
        var factory = Protocol.Create(builder => builder.Protocols.RegisterExampleProtocol());
        var recording = new PacketRecordingSession(factory, PacketRecordingFormat.Binary, stream);
        capture.AttachRecording(recording);
        var message = new ExampleMessage1 { Value1 = 1 };
        fixture.Rx.OnNext(message);

        // Act
        await capture.DisposeAsync();

        // Assert
        Assert.False(recording.IsRecording);
        Assert.Equal(message.Serialize(), stream.ToArray());
        Assert.False(stream.CanWrite);
    }

    [Fact]
    public async Task Dispose_RecordingWriterBlocked_ReturnsBeforeAsyncDisposalDrainsWriter()
    {
        // Arrange
        using var fixture = new Fixture();
        using var capture = fixture.CreateCapture();
        var stream = new GatedRecordingStream();
        var factory = Protocol.Create(builder => builder.Protocols.RegisterExampleProtocol());
        var recording = new PacketRecordingSession(factory, PacketRecordingFormat.Binary, stream);
        capture.AttachRecording(recording);
        bool isRecordingAfterDispose;
        bool isAsyncDisposeCompletedWhileWriterBlocked;

        // Act
        try
        {
            fixture.Rx.OnNext(new ExampleMessage1());
            output.WriteLine("Waiting for the writer to start.");
            await stream.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
            output.WriteLine("Writer started and is blocked on the release gate.");

            output.WriteLine("Waiting for synchronous disposal while the writer is blocked.");
            await Task.Run(capture.Dispose, TestContext.Current.CancellationToken);
            output.WriteLine("Synchronous disposal returned while the writer is blocked.");
            isRecordingAfterDispose = recording.IsRecording;
            isAsyncDisposeCompletedWhileWriterBlocked = capture.DisposeAsync().IsCompleted;
        }
        finally
        {
            stream.Release.TrySetResult();
            output.WriteLine("Release gate signalled; waiting for disposal to finish.");
            // Cleanup must still observe the writer after test cancellation.
            await capture.DisposeAsync();
            output.WriteLine("Asynchronous disposal completed and the stream is closed.");
        }

        // Assert
        Assert.False(isRecordingAfterDispose);
        Assert.False(isAsyncDisposeCompletedWhileWriterBlocked);
        Assert.Equal(1, recording.MessagesWritten);
        Assert.False(stream.CanWrite);
    }

    private sealed class GatedRecordingStream : MemoryStream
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

    private sealed class TestDeviceId(string name) : DeviceId(name)
    {
        public override string AsString() => DeviceClass;
    }

    public class InterfaceStub : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Handler(targetMethod!, args);
    }

    private static T Stub<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var result = DispatchProxy.Create<T, InterfaceStub>();
        ((InterfaceStub)(object)result).Handler = handler;
        return result;
    }

    private sealed class Fixture : IDisposable
    {
        public Subject<IProtocolMessage> Rx { get; } = new();
        public Subject<IProtocolMessage> Tx { get; } = new();
        public Subject<Exception> Errors { get; } = new();
        public Subject<IProtocolEndpoint> EndpointAdded { get; } = new();
        public Subject<IProtocolEndpoint> EndpointRemoved { get; } = new();
        public Subject<IProtocolPort> PortAdded { get; } = new();
        public Subject<IProtocolPort> PortRemoved { get; } = new();
        public Func<IProtocolMessage, DeviceAddress?> SourceAddress { get; set; } = _ => null;
        public Func<IProtocolMessage, DeviceId?> Identify { get; set; } = _ => null;
        public string PortDisplayName { get; set; } = "TCP · localhost:1234";
        public string PortDescription { get; set; } = "tcp://localhost:1234/";
        public string EndpointDisplayName { get; set; } = "127.0.0.1:5678";
        public string EndpointDescription { get; set; } = "TCP · 127.0.0.1:1234 → 127.0.0.1:5678";
        public IProtocolPort Port { get; }
        public IProtocolEndpoint Endpoint { get; }
        private readonly IDeviceManager _manager;

        public Fixture()
        {
            Endpoint = Stub<IProtocolEndpoint>(
                (method, _) =>
                    method.Name switch
                    {
                        "get_Id" => "endpoint",
                        "get_DisplayName" => EndpointDisplayName,
                        "get_Description" => EndpointDescription,
                        "get_IsDisposed" => false,
                        "get_OnRxMessage" => Rx,
                        "get_OnTxMessage" => Tx,
                        "get_OnRxError" or "get_OnTxError" => Errors,
                        _ => throw new NotSupportedException(method.Name),
                    }
            );
            Port = Stub<IProtocolPort>(
                (method, _) =>
                    method.Name switch
                    {
                        "get_Id" => "port",
                        "get_DisplayName" => PortDisplayName,
                        "get_Description" => PortDescription,
                        "get_Config" => new ProtocolPortConfig(new Uri("tcp://localhost:1234")),
                        "get_IsDisposed" => false,
                        "get_Endpoints" => ImmutableArray.Create(Endpoint),
                        "get_EndpointAdded" => EndpointAdded,
                        "get_EndpointRemoved" => EndpointRemoved,
                        _ => throw new NotSupportedException(method.Name),
                    }
            );
            var router = Stub<IProtocolRouter>(
                (method, _) =>
                    method.Name switch
                    {
                        "get_Ports" => ImmutableArray.Create(Port),
                        "get_AvailableProtocols" => ImmutableArray<ProtocolInfo>.Empty,
                        "get_PortAdded" => PortAdded,
                        "get_PortRemoved" => PortRemoved,
                        _ => throw new NotSupportedException(method.Name),
                    }
            );
            _manager = Stub<IDeviceManager>(
                (method, args) =>
                {
                    if (method.Name == "TryGetSourceAddress")
                    {
                        var address = SourceAddress((IProtocolMessage)args![0]!);
                        args[1] = address ?? default;
                        return address.HasValue;
                    }
                    if (method.Name == "TryIdentify")
                    {
                        var device = Identify((IProtocolMessage)args![0]!);
                        args[1] = device;
                        return device != null;
                    }
                    return method.Name switch
                    {
                        "get_Router" => router,
                        _ => throw new NotSupportedException(method.Name),
                    };
                }
            );
        }

        public PacketCaptureService CreateCapture(int maximum = 10, long bytes = 1024 * 1024) =>
            new(
                _manager,
                TimeProvider.System,
                [new DefaultPacketFieldSource()],
                Options.Create(
                    new PacketInspectorOptions { MaximumPackets = maximum, MaximumBytes = bytes }
                ),
                NullLogger<PacketCaptureService>.Instance
            );

        public void Dispose()
        {
            Rx.Dispose();
            Tx.Dispose();
            Errors.Dispose();
            EndpointAdded.Dispose();
            EndpointRemoved.Dispose();
            PortAdded.Dispose();
            PortRemoved.Dispose();
        }
    }
}
