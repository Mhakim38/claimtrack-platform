using ClaimTrack.Worker.Data;

namespace ClaimTrack.Api.Tests.Integration;

public class NotificationTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task A_claimant_gets_only_their_own_notifications()
    {
        var mine = await AddNotificationAsync(Claimant);
        var theirs = await AddNotificationAsync(OtherClaimant);

        var list = await ReadAsync(await SendAsync(Claimant, HttpMethod.Get, "/notifications"));

        var ids = list.EnumerateArray().Select(n => n.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(mine, ids);
        Assert.DoesNotContain(theirs, ids);
    }

    /// <summary>Written directly, standing in for the Worker.</summary>
    private async Task<Guid> AddNotificationAsync(Guid userId)
    {
        await using var db = Api.NotificationsDb();
        var notification = new Notification
        {
            Id = Guid.NewGuid(), UserId = userId, ClaimId = Guid.NewGuid(),
            Message = "Test notification.", CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();
        return notification.Id;
    }
}
