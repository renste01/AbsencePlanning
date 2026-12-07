using System.ComponentModel.DataAnnotations;
using Infra;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Service;



public class NotificationService(DatabaseConnection db, TimeProvider timeProvider)
{
    private readonly DatabaseConnection _db = db;
    
    

    //this is for when the notification gets created
    public async Task CreateAsync(int userId, string type, string content)
    {
        await _db.InsertAsync(new Notification
        {
            UserAccountId = userId,
            Type = type,
            Content = content,
            CreatedAt = DateTime.UtcNow,
            Seen = false
        });
    }
    
    //this finds which user the notification is supposed to go to
    public async Task<List<NotificationDto>> GetForUserAsync(int userId, bool onlyUnseen = false)
    {
        return await _db.Notifications
            .Where(n => n.UserAccountId == userId && (!onlyUnseen || !n.Seen))
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto(n.NotificationId, n.Content, n.Type, n.CreatedAt, n.Seen))
            .ToListAsync();
    }
    
    //counts the amount of unseen notifications
    public async Task<int> CountUnseenAsync(int userId)
    {
        return await _db.Notifications
            .CountAsync(n => n.UserAccountId == userId && !n.Seen);
    }

    
    //checks if the notification has been seen, then returns the amount seen
    public async Task<bool> MarkSeenAsync(int userId, int notificationId)
    {
        var updated = await _db.Notifications
            .Where(n => n.NotificationId == notificationId && n.UserAccountId == userId)
            .Set(n => n.Seen, true)
            .UpdateAsync();
        
        return updated > 0;
    }
    
    //made to make a convenient "clear all" button
    public async Task MarkAllSeenAsync(int userId)
    {
        await _db.Notifications
            .Where(n => n.UserAccountId == userId && !n.Seen)
            .Set(n => n.Seen, true)
            .UpdateAsync();
    }
    
    //creates a deadline warning if the time of year is correct
    public async Task CreateDeadlineWarningIfDueAsync(int userId)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
        var deadline = new DateOnly(today.Year, 12, 5);

        if (today < deadline) return;

        var alreadyWarned = await _db.Notifications.AnyAsync(n =>
            n.UserAccountId == userId
            && n.Type == NotificationTypes.DeadlineWarning
            && n.CreatedAt.Year == today.Year);

        if (alreadyWarned) return;

        await CreateAsync(
            userId,
            NotificationTypes.DeadlineWarning,
            "Der er en måned til fristen for registrering.");
    }
    
}

public record NotificationDto(int NotificationId, string Content, string Type, DateTime CreatedAt, bool Seen);