using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.Models.Learning;

public sealed class Resource : BaseEntity
{
    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    public ResourceType Type { get; set; }
    [MaxLength(24000)] public string? Content { get; set; }
    [MaxLength(2048), Url] public string? ExternalUrl { get; set; }
    public int Order { get; set; }
    public bool IsRequired { get; set; } = true;
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    public ICollection<ResourceProgress> ProgressRecords { get; set; } = [];
}
