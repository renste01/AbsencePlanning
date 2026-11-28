using LinqToDB.Mapping;

namespace Infra.Entities;

[Table("Notifications")]
public class Notification
{
    [PrimaryKey, Identity] public int NotificationId { get; set; }

    [Column, NotNull] public int UserAccountId { get; set; } 
    
    [Column, NotNull] public string Content { get; set; } = "";

    [Column, NotNull] public string Type { get; set; } = "";

    [Column, NotNull] public DateTime CreatedAt { get; set; }

    [Column, NotNull] public bool Seen { get; set; }
    
    [Association(ThisKey = nameof(UserAccountId), OtherKey = nameof(UserAccount.UserAccountId), CanBeNull = true)]
    public UserAccount ? UserAccount { get; set; }
}
    
