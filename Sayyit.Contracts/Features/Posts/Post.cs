using System;
using System.Text.Json.Serialization;

namespace Sayyit.Contracts.Features.Posts
{
    public class Post
    {
        public long PostId { get; set; }

        public Guid UserId { get; set; }

        public long? ParentPostId { get; set; }

        public string AuthorDisplayName { get; set; } = string.Empty;

        public string Body { get; set; } = string.Empty;

        public PostSide Side { get; set; }

        public DateTime CreatedUtc { get; set; }

        public DateTime? UpdatedUtc { get; set; }

        public bool IsDeleted { get; set; }

        public decimal LeftRightScore { get; set; }

        [JsonIgnore]
        public PostSide? ReplierSide { get; set; }

        [JsonIgnore]
        public decimal? ReplyResponse { get; set; }

        public int LikeCount { get; set; }

        public int DislikeCount { get; set; }

        public PostSummary? LeftReply { get; set; }

        public PostSummary? RightReply { get; set; }

        public PostSummary? MiddleReply { get; set; }
    }
}
