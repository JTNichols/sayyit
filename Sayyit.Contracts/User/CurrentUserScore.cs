using System.Text.Json.Serialization;

namespace Sayyit.Contracts.User;

public sealed class CurrentUserScore
{
    [JsonRequired]
    public decimal LeftRightScore { get; set; }
}
