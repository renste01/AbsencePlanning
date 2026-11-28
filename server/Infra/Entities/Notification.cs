using LinqToDB.Mapping;

namespace Infra.Entities;

[Table("Notification")]
public class Notification
{
    [PrimaryKey, Identity] public int NotificationId { get; set; }

    [Column, NotNull] public int UserAccountId { get; set; } 
    
    [Column, NotNull] public string Content { get; set; } = "";

    [Column, NotNull] public string Type { get; set; } = "";

    [Column, NotNull] public DateTime CreatedAt { get; set; }

    [Column, NotNull] public bool Seen { get; set; }
}
    
