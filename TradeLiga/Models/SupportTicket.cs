using System.ComponentModel.DataAnnotations;

namespace TradeLiga.Models;

public enum TicketStatus
{
    [Display(Name = "Ожидает ответа поддержки")] AwaitingSupport,
    [Display(Name = "Поддержка ответила")] Answered,
    [Display(Name = "Закрыто")] Closed
}

public class SupportTicket
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public string OwnerId { get; set; } = null!;
    public AppUser Owner { get; set; } = null!;
    [MaxLength(120)]
    public string Subject { get; set; } = null!;
    public TicketStatus Status { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<SupportReply> Replies { get; set; } = [];
}

public class SupportReply
{
    public int Id { get; set; }
    public int SupportTicketId { get; set; }
    public string AuthorId { get; set; } = null!;
    public AppUser Author { get; set; } = null!;
    [MaxLength(2000)]
    public string Body { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class TicketInput
{
    public int? OrderId { get; set; }
    [Required(ErrorMessage = "Укажите тему обращения.")]
    [StringLength(120, ErrorMessage = "В теме допускается до 120 символов.")]
    public string Subject { get; set; } = "";

    [Required(ErrorMessage = "Опишите вопрос.")]
    [StringLength(2000, ErrorMessage = "В сообщении допускается до 2000 символов.")]
    public string Body { get; set; } = "";
}
