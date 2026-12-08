namespace XCloneAPI.DTOs
{
    public class NotificationResponse
    {
        public int Id { get; set; }

        // "reply", "repost", "mention", or "quote"
        public string Type { get; set; }

        // Who replied / reposted / mentioned / quoted
        public UserResponse Actor { get; set; }

        // The post to open: the reply, the post that was reposted, the post that mentions you, or the quote
        public int PostId { get; set; }
        public string PostContent { get; set; }

        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
