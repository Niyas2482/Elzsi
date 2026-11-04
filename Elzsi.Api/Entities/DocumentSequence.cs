namespace Elzsi.Api.Entities;

public class DocumentSequence
{
    public long OrganizationId { get; set; }
    public string SequenceKey { get; set; } = "";   // e.g. "WRK"
    public long NextValue { get; set; }             // the last number given out
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}