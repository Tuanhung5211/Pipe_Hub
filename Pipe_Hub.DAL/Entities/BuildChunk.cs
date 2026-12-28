namespace Pipe_Hub.DAL.Entities;

public sealed class BuildChunk
{
    public int BuildId { get; set; }
    public int Sequence { get; set; }
    public byte[] Data { get; set; } = [];
}
