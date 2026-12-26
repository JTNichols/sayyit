namespace Sayyit.API.Features.Confidence;

public sealed class ConfidenceAggregate
{
    public Guid UserId { get; set; }
    public int ActivityDays { get; set; }
    public int PostDays { get; set; }
    public decimal ResponderWeight { get; set; }
}

public sealed class UserActivityDay
{
    public Guid UserId { get; set; }
    public DateTime ActivityDateUtc { get; set; }
    public bool LoggedIn { get; set; }
    public bool ReadContent { get; set; }
}

public sealed class ConfidenceSnapshot
{
    public DateTime SnapshotDateUtc { get; set; }
    public Guid UserId { get; set; }
    public decimal Confidence { get; set; }
    public decimal EMail { get; set; }
    public decimal Phone { get; set; }
    public decimal A { get; set; }
    public decimal P { get; set; }
    public decimal R { get; set; }
}
