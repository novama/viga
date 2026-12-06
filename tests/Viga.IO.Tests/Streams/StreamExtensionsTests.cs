using Viga.IO.Streams;

namespace Viga.IO.Tests.Streams;

public class StreamExtensionsTests
{
    private static readonly byte[] Data = [.. Enumerable.Range(0, 100_000).Select(index => (byte)(index * 7))];

    [Fact]
    public async Task ReadToEnd_ReadsFromTheCurrentPositionToTheEnd()
    {
        using var stream = new MemoryStream(Data) { Position = 3 };
        stream.ReadToEnd().ShouldBe(Data[3..]);
        stream.Position.ShouldBe(Data.Length);

        using var asyncStream = new MemoryStream(Data) { Position = 3 };
        (await asyncStream.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(Data[3..]);
        asyncStream.Position.ShouldBe(Data.Length);
    }

    [Fact]
    public async Task ReadToEnd_OfAStreamAtItsEnd_IsEmpty()
    {
        using var stream = new MemoryStream(Data) { Position = Data.Length };

        stream.ReadToEnd().ShouldBeEmpty();
        (await new MemoryStream().ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ReadToEnd_ReadsStreamsThatCannotSeek()
    {
        using var stream = new ForwardOnlyStream(Data);
        stream.ReadToEnd().ShouldBe(Data);

        using var asyncStream = new ForwardOnlyStream(Data);
        (await asyncStream.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe(Data);
    }

    [Fact]
    public void ReadToEnd_ReadsEverythingWhenTheLengthIsWrong()
    {
        // A seekable stream that grew after Length was read, or reports too little.
        using var stream = new UnderreportingStream(Data, reportedLength: 10);

        stream.ReadToEnd().ShouldBe(Data);
    }

    [Fact]
    public void ReadToEnd_ReturnsAnArrayIndependentOfTheSource()
    {
        var source = Data.ToArray();
        using var stream = new MemoryStream(source);

        var result = stream.ReadToEnd();
        result[0] ^= 0xFF;

        source[0].ShouldBe(Data[0]);
    }

    [Fact]
    public async Task ReadToEnd_RejectsNullWriteOnlyAndOversizedStreams()
    {
        Stream source = null!;
        Should.Throw<ArgumentNullException>(() => source.ReadToEnd()).ParamName.ShouldBe("source");
        Should.Throw<ArgumentNullException>(() => { _ = source.ReadToEndAsync(CancellationToken.None); }).ParamName.ShouldBe("source");

        using var writeOnly = new WriteOnlyStream();
        Should.Throw<NotSupportedException>(() => writeOnly.ReadToEnd());
        Should.Throw<NotSupportedException>(() => { _ = writeOnly.ReadToEndAsync(CancellationToken.None); });

        using var huge = new UnderreportingStream([], reportedLength: long.MaxValue);
        Should.Throw<IOException>(() => huge.ReadToEnd());

        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var exception = await Record.ExceptionAsync(() => new ForwardOnlyStream(Data).ReadToEndAsync(canceled.Token));
        exception.ShouldNotBeNull().ShouldBeAssignableTo<OperationCanceledException>();
    }

    private sealed class ForwardOnlyStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
    }

    private sealed class UnderreportingStream(byte[] data, long reportedLength) : MemoryStream(data)
    {
        public override long Length => reportedLength;
    }

    private sealed class WriteOnlyStream : MemoryStream
    {
        public override bool CanRead => false;
    }
}
