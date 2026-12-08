using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using XCloneAPI.Data;
using XCloneAPI.Tests.Infrastructure;

namespace XCloneAPI.Tests;

/// <summary>The migration that adds posts.quoted_post_id / is_quote: old posts are plain posts, and it can come off again.</summary>
public sealed class QuotePostMigrationTests : IAsyncLifetime
{
    private const string MigrationBefore = "AddPostEditedAt";

    private readonly TestDatabase _database = new();

    public Task InitializeAsync() => _database.CreateAsync();

    public Task DisposeAsync() => _database.DropAsync();

    private static async Task<int> InsertOldPostAsync(AppDbContext db)
    {
        var userIds = await db.Database.SqlQuery<int>($@"
            INSERT INTO users (username, email, password_hash, display_name, bio, avatar_url, created_at, updated_at)
            VALUES ('old_author', 'old_author@old.example.test', 'x', 'Old Author', '', '', now(), now())
            RETURNING id AS ""Value""").ToListAsync();
        var postIds = await db.Database.SqlQuery<int>($@"
            INSERT INTO posts (user_id, content, media_urls, likes_count, retweets_count, replies_count, created_at, updated_at)
            VALUES ({userIds.Single()}, 'written before quotes existed', ARRAY[]::text[], 0, 0, 0, now(), now())
            RETURNING id AS ""Value""").ToListAsync();
        return postIds.Single();
    }

    private static Task<int> ColumnCountAsync(AppDbContext db, string column) =>
        db.Database.SqlQuery<int>($@"
            SELECT count(*)::int AS ""Value"" FROM information_schema.columns
            WHERE table_name = 'posts' AND column_name = {column}").SingleAsync();

    [Fact]
    public async Task PostsFromBeforeTheColumns_ArePlainPosts()
    {
        await using var db = _database.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        Assert.Equal(0, await ColumnCountAsync(db, "quoted_post_id"));
        var oldPost = await InsertOldPostAsync(db);

        await migrator.MigrateAsync();

        Assert.Equal(1, await ColumnCountAsync(db, "quoted_post_id"));
        var post = await db.Posts.AsNoTracking().SingleAsync(p => p.Id == oldPost);
        Assert.False(post.IsQuote);
        Assert.Null(post.QuotedPostId);
    }

    [Fact]
    public async Task TheMigrationCanBeTakenOff_EvenWhenItsObjectsAreAlreadyGone_AndPutOnAgain()
    {
        await using var db = _database.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await db.Database.MigrateAsync();

        // As in a database built by hand: the columns and the index are already gone before the migration is reverted
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE posts DROP CONSTRAINT \"FK_posts_posts_quoted_post_id\"");
        await db.Database.ExecuteSqlRawAsync("DROP INDEX \"IX_posts_quoted_post_id\"");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE posts DROP COLUMN quoted_post_id");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE posts DROP COLUMN is_quote");
        await migrator.MigrateAsync(MigrationBefore);

        Assert.Equal(0, await ColumnCountAsync(db, "quoted_post_id"));
        Assert.DoesNotContain(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("AddQuotePosts"));

        await migrator.MigrateAsync();

        Assert.Equal(1, await ColumnCountAsync(db, "quoted_post_id"));
        Assert.Equal(1, await ColumnCountAsync(db, "is_quote"));
    }
}
