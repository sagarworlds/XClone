namespace XCloneAPI.DTOs
{
    // The post a quote embeds: only what is shown, one level deep (a quote of a quote does not nest further)
    public class QuotedPostResponse
    {
        public int Id { get; set; }
        public UserResponse User { get; set; }
        public string Content { get; set; }
        public string[] MediaUrls { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
