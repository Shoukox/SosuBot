using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SosuBot.Database.Models;

public record TelegramChat
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long ChatId { get; init; }
    public List<long>? ChatMembers { get; set; }
    public List<long>? ExcludeFromChatstats { get; set; }
    public int? LastBeatmapId { get; set; }
    public string LanguageCode { get; set; } = "ru";

    /// <summary>Whether /user and /score answer with text or pictures here; see <see cref="Models.ReplyStyle" />.</summary>
    public ReplyStyle ReplyStyle { get; set; } = ReplyStyle.Text;
    public List<int>? TrackedPlayers { get; set; }
    public List<int>? BlockedTopicIds { get; set; }
}