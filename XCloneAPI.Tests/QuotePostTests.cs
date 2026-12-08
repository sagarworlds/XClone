using System.Net;
using System.Net.Http.Json;
using XCloneAPI.DTOs;
using XCloneAPI.Tests.Infrastructure;

namespace XCloneAPI.Tests;

/// <summary>Quote posts (POST /api/posts/{id}/quotes): what is embedded, notifications, and what deleting either side does.</summary>
[Collection(ApiCollection.Name)]
public class QuotePostTests(ApiFixture api)
{
    private static List<NotificationResponse> OfType(IEnumerable<NotificationResponse> notifications, string type) =>
        notifications.Where(n => n.Type == type).ToList();

    // ---- creating a quote -----------------------------------------------------------------------------------------

    [Fact]
    public async Task AQuote_IsAnOrdinaryTopLevelPost_ThatAlsoEmbedsTheOriginal()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var image = await bob.UploadImageAsync();
        var created = await bob.CreatePostWithImagesAsync("the original post", image);
        var original = await bob.GetPostAsync(created.Id);

        var quote = await alice.QuoteAsync(original.Id, "look at this");

        Assert.Equal("look at this", quote.Content);
        Assert.Null(quote.ParentPostId);
        Assert.True(quote.IsQuote);
        Assert.NotNull(quote.QuotedPost);
        Assert.Equal(original.Id, quote.QuotedPost!.Id);
        Assert.Equal(bob.Id, quote.QuotedPost.User.Id);
        Assert.Equal(bob.Username, quote.QuotedPost.User.Username);
        Assert.Equal("the original post", quote.QuotedPost.Content);
        Assert.Equal(new[] { image }, quote.QuotedPost.MediaUrls);
        Assert.Equal(original.CreatedAt, quote.QuotedPost.CreatedAt);
    }

    [Fact]
    public async Task AQuoteOfAReply_EmbedsTheReply_NotTheThreadItIsIn()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var carol = await api.RegisterAsync("carol");
        var root = await bob.CreatePostAsync("a question");
        var reply = await bob.ReplyAsync(root.Id, "the answer");

        var quote = await carol.QuoteAsync(reply.Id, "good answer");

        Assert.Equal(reply.Id, quote.QuotedPost!.Id);
        Assert.Equal("the answer", quote.QuotedPost.Content);
    }

    [Fact]
    public async Task AQuoteOfAQuote_EmbedsOnlyTheOneItQuotes_OneLevelDeep()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await alice.CreatePostAsync("first");
        var firstQuote = await bob.QuoteAsync(original.Id, "second");

        var secondQuote = await alice.QuoteAsync(firstQuote.Id, "third");

        Assert.Equal(firstQuote.Id, secondQuote.QuotedPost!.Id);
        Assert.Equal("second", secondQuote.QuotedPost.Content);
    }

    [Fact]
    public async Task CanQuoteYourOwnPost()
    {
        var alice = await api.RegisterAsync("alice");
        var original = await alice.CreatePostAsync("mine");

        var quote = await alice.QuoteAsync(original.Id, "again");

        Assert.Equal(original.Id, quote.QuotedPost!.Id);
        Assert.Empty(await alice.NotificationsAsync());
    }

    [Fact]
    public async Task AQuoteCanHaveItsOwnImages_SeparateFromTheOriginals()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var originalImage = await bob.UploadImageAsync();
        var original = await bob.CreatePostWithImagesAsync("original", originalImage);
        var quoteImage = await alice.UploadImageAsync();

        var quote = await alice.QuoteAsync(original.Id, "mine has a picture too", quoteImage);

        Assert.Equal(new[] { quoteImage }, quote.MediaUrls);
        Assert.Equal(new[] { originalImage }, quote.QuotedPost!.MediaUrls);
    }

    [Fact]
    public async Task AnImageThatWasNotUploadedHere_IsRefused_LikeOnAnyOtherPost()
    {
        var alice = await api.RegisterAsync("alice");
        var original = await alice.CreatePostAsync("original");

        var response = await alice.PostAsync($"/api/posts/{original.Id}/quotes", new { content = "x", mediaUrls = new[] { "/uploads/" + new string('a', 32) + ".png" } });

        await response.ShouldBeAsync(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyContent_IsRefused(string? content)
    {
        var alice = await api.RegisterAsync("alice");
        var original = await alice.CreatePostAsync("original");

        var response = await alice.PostAsync($"/api/posts/{original.Id}/quotes", new { content });

        await response.ShouldBeAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task QuotingAPostThatDoesNotExist_Is404()
    {
        var alice = await api.RegisterAsync("alice");

        var response = await alice.PostAsync("/api/posts/2000000000/quotes", new { content = "x" });

        await response.ShouldBeAsync(HttpStatusCode.NotFound);
        Assert.Equal("Post not found", await response.ReadMessageAsync());
    }

    [Fact]
    public async Task SignedOutVisitors_CannotQuote()
    {
        var alice = await api.RegisterAsync("alice");
        var original = await alice.CreatePostAsync("original");

        var response = await api.Anonymous.PostAsJsonAsync($"/api/posts/{original.Id}/quotes", new { content = "x" });

        await response.ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    // ---- notifications ----------------------------------------------------------------------------------------------

    [Fact]
    public async Task TheAuthorOfTheOriginal_IsTold_PointingAtTheQuote()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");

        var quote = await alice.QuoteAsync(original.Id, "my take on this");

        var told = Assert.Single(OfType(await bob.NotificationsAsync(), "quote"));
        Assert.Equal(alice.Id, told.Actor.Id);
        Assert.Equal(quote.Id, told.PostId);
        Assert.Equal("my take on this", told.PostContent);
        Assert.False(told.IsRead);
        Assert.Equal(1, await bob.UnreadCountAsync());
    }

    [Fact]
    public async Task MentioningTheOriginalAuthorInTheQuote_DoesNotAlsoSendAMention()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");

        await alice.QuoteAsync(original.Id, $"hey @{bob.Username}, check this out");

        var notifications = await bob.NotificationsAsync();
        Assert.Single(OfType(notifications, "quote"));
        Assert.Empty(OfType(notifications, "mention"));
    }

    [Fact]
    public async Task EditingAQuoteToMentionTheOriginalAuthor_DoesNotSendADuplicateMention()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "nice post");

        await (await alice.PutAsync($"/api/posts/{quote.Id}", new { content = $"nice post @{bob.Username}" }))
            .ShouldBeAsync(HttpStatusCode.OK);

        var notifications = await bob.NotificationsAsync();
        Assert.Single(OfType(notifications, "quote"));
        Assert.Empty(OfType(notifications, "mention"));
    }

    [Fact]
    public async Task MentioningSomeoneElse_StillNotifiesThem_AsAMention()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var carol = await api.RegisterAsync("carol");
        var original = await bob.CreatePostAsync("original");

        await alice.QuoteAsync(original.Id, $"@{carol.Username} look at this");

        Assert.Single(OfType(await bob.NotificationsAsync(), "quote"));
        Assert.Single(OfType(await carol.NotificationsAsync(), "mention"));
    }

    [Fact]
    public async Task UndoingAQuote_IsJustDeletingThePost_AndTakesTheNotificationBackToo()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "my take");
        Assert.Single(OfType(await bob.NotificationsAsync(), "quote"));

        await (await alice.DeleteAsync($"/api/posts/{quote.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.Empty(OfType(await bob.NotificationsAsync(), "quote"));
    }

    // ---- deleting either side --------------------------------------------------------------------------------------

    [Fact]
    public async Task DeletingTheOriginal_LeavesTheQuoteWithNoEmbeddedPost_ButStillMarkedAsAQuote()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "my take");

        await (await bob.DeleteAsync($"/api/posts/{original.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        var reloaded = await alice.GetPostAsync(quote.Id);
        Assert.True(reloaded.IsQuote);
        Assert.Null(reloaded.QuotedPost);
        Assert.Equal("my take", reloaded.Content);
    }

    [Fact]
    public async Task DeletingTheQuote_DoesNotTouchTheOriginal()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "my take");

        await (await alice.DeleteAsync($"/api/posts/{quote.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        var stillThere = await bob.GetPostAsync(original.Id);
        Assert.Equal("original", stillThere.Content);
        await (await api.Anonymous.GetAsync($"/api/posts/{quote.Id}")).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    // ---- everywhere else a post shows up --------------------------------------------------------------------------

    [Fact]
    public async Task AppearsOnceInTheAuthorsFollowersFeeds_AndOnTheAuthorsProfile()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var carol = await api.RegisterAsync("carol");
        await carol.FollowAsync(alice);
        var original = await bob.CreatePostAsync("original");

        var quote = await alice.QuoteAsync(original.Id, "my take");

        var feed = await carol.FeedAsync();
        Assert.Single(feed, p => p.Id == quote.Id);
        var onProfile = await api.Anonymous.GetItemsAsync<PostResponse>($"/api/posts/user/{alice.Id}");
        var found = Assert.Single(onProfile, p => p.Id == quote.Id);
        Assert.True(found.IsQuote);
        Assert.Equal(original.Id, found.QuotedPost!.Id);
    }

    [Fact]
    public async Task CountsTowardsThePostsCount_LikeAnyTopLevelPost()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var before = (await alice.GetAsync<UserResponse>("/api/users/profile")).PostsCount;

        await alice.QuoteAsync(original.Id, "my take");

        var after = (await alice.GetAsync<UserResponse>("/api/users/profile")).PostsCount;
        Assert.Equal(before + 1, after);
    }

    [Fact]
    public async Task IsFoundByItsOwnText_InSearch()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original zzzflorb");
        var word = "zzzquote" + Guid.NewGuid().ToString("N")[..10];

        var quote = await alice.QuoteAsync(original.Id, $"my take on {word}");

        var found = await alice.GetItemsAsync<PostResponse>($"/api/posts/search?query={word}", take: 10);
        Assert.Single(found, p => p.Id == quote.Id);
    }

    [Fact]
    public async Task AHashtagInTheQuotesOwnText_IsFoundByThatTag()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original, no tags here");
        var tag = "t" + Guid.NewGuid().ToString("N")[..14];

        var quote = await alice.QuoteAsync(original.Id, $"my take #{tag}");

        var found = await api.Anonymous.GetItemsAsync<PostResponse>($"/api/posts/hashtag/{tag}", take: 10);
        Assert.Single(found, p => p.Id == quote.Id);
    }

    [Fact]
    public async Task CanBeRepostedAndLiked_LikeAnyOtherPost()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var original = await bob.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "my take");

        Assert.True(await bob.ToggleLikeAsync(quote.Id));
        Assert.True(await bob.ToggleRetweetAsync(quote.Id));

        var reloaded = await bob.GetPostAsync(quote.Id);
        Assert.True(reloaded.IsLiked);
        Assert.True(reloaded.IsRetweeted);
        Assert.Equal(1, reloaded.LikesCount);
        Assert.Equal(1, reloaded.RetweetsCount);
    }

    [Fact]
    public async Task ARepostOfAQuote_StillShowsTheEmbeddedOriginal()
    {
        var alice = await api.RegisterAsync("alice");
        var bob = await api.RegisterAsync("bob");
        var carol = await api.RegisterAsync("carol");
        await carol.FollowAsync(bob);
        var original = await alice.CreatePostAsync("original");
        var quote = await alice.QuoteAsync(original.Id, "my take");
        await bob.ToggleRetweetAsync(quote.Id);

        var entry = Assert.Single(await carol.FeedAsync());
        Assert.Equal(bob.Id, entry.RetweetedBy!.Id);
        Assert.True(entry.IsQuote);
        Assert.Equal(original.Id, entry.QuotedPost!.Id);
    }

    [Fact]
    public async Task APlainPost_IsNotAQuote_AndEmbedsNothing()
    {
        var alice = await api.RegisterAsync("alice");

        var post = await alice.CreatePostAsync("just a post");

        Assert.False(post.IsQuote);
        Assert.Null(post.QuotedPost);
    }
}
