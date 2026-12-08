using Microsoft.EntityFrameworkCore;
using XCloneAPI.Models;

namespace XCloneAPI.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Post> Posts { get; set; }
        public DbSet<Like> Likes { get; set; }
        public DbSet<Retweet> Retweets { get; set; }
        public DbSet<Follow> Follows { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<PostHashtag> PostHashtags { get; set; }
        public DbSet<PostMention> PostMentions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User Configuration
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Post Configuration
            modelBuilder.Entity<Post>()
                .HasOne(p => p.User)
                .WithMany(u => u.Posts)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Post>()
                .HasOne(p => p.ParentPost)
                .WithMany(p => p.Replies)
                .HasForeignKey(p => p.ParentPostId)
                .OnDelete(DeleteBehavior.Cascade);

            // A quote points at another post; deleting the quoted post only clears the pointer, the quote stays
            modelBuilder.Entity<Post>()
                .HasOne(p => p.QuotedPost)
                .WithMany()
                .HasForeignKey(p => p.QuotedPostId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Post>()
                .HasIndex(p => p.QuotedPostId);

            // Replies are read per parent and per author in id order (cursor paging)
            modelBuilder.Entity<Post>()
                .HasIndex(p => new { p.ParentPostId, p.Id });

            modelBuilder.Entity<Post>()
                .HasIndex(p => new { p.UserId, p.Id });

            modelBuilder.Entity<Post>()
                .HasIndex(p => p.CreatedAt);

            // Hashtag Configuration: one row per tag of a post, gone with the post; read by tag, newest post first
            modelBuilder.Entity<PostHashtag>()
                .HasKey(h => new { h.PostId, h.Tag });

            modelBuilder.Entity<PostHashtag>()
                .HasOne(h => h.Post)
                .WithMany(p => p.Hashtags)
                .HasForeignKey(h => h.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PostHashtag>()
                .HasIndex(h => new { h.Tag, h.PostId });

            // Mention Configuration: one row per user named in a post, gone with the post or the user
            modelBuilder.Entity<PostMention>()
                .HasKey(m => new { m.PostId, m.UserId });

            modelBuilder.Entity<PostMention>()
                .HasOne(m => m.Post)
                .WithMany(p => p.Mentions)
                .HasForeignKey(m => m.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PostMention>()
                .HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PostMention>()
                .HasIndex(m => m.UserId);

            // Like Configuration
            modelBuilder.Entity<Like>()
                .HasOne(l => l.User)
                .WithMany(u => u.Likes)
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Like>()
                .HasOne(l => l.Post)
                .WithMany(p => p.Likes)
                .HasForeignKey(l => l.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Like>()
                .HasIndex(l => new { l.UserId, l.PostId })
                .IsUnique();

            modelBuilder.Entity<Like>()
                .HasIndex(l => l.PostId);

            // Retweet Configuration
            modelBuilder.Entity<Retweet>()
                .HasOne(r => r.User)
                .WithMany(u => u.Retweets)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Retweet>()
                .HasOne(r => r.Post)
                .WithMany(p => p.Retweets)
                .HasForeignKey(r => r.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Retweet>()
                .HasIndex(r => new { r.UserId, r.PostId })
                .IsUnique();

            modelBuilder.Entity<Retweet>()
                .HasIndex(r => r.PostId);

            // Follow Configuration
            modelBuilder.Entity<Follow>()
                .HasOne(f => f.Follower)
                .WithMany(u => u.FollowingList)
                .HasForeignKey(f => f.FollowerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Follow>()
                .HasOne(f => f.Following)
                .WithMany(u => u.FollowerList)
                .HasForeignKey(f => f.FollowingId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Follow>()
                .HasIndex(f => new { f.FollowerId, f.FollowingId })
                .IsUnique();

            // The followers and the following of a user are read newest first, in id order (cursor paging)
            modelBuilder.Entity<Follow>()
                .HasIndex(f => new { f.FollowingId, f.Id });

            modelBuilder.Entity<Follow>()
                .HasIndex(f => new { f.FollowerId, f.Id });

            // Notification Configuration
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Recipient)
                .WithMany()
                .HasForeignKey(n => n.RecipientId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Actor)
                .WithMany()
                .HasForeignKey(n => n.ActorId)
                .OnDelete(DeleteBehavior.Cascade);

            // Deleting a post (or a reply) takes the notifications about it along
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Post)
                .WithMany()
                .HasForeignKey(n => n.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Notification>()
                .Property(n => n.Type)
                .HasConversion<string>()
                .HasMaxLength(20);

            // "Unread count" and "newest first" are both per recipient
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.RecipientId, n.IsRead });

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.RecipientId, n.Id });

            modelBuilder.Entity<Notification>()
                .HasIndex(n => n.PostId);
        }
    }
}