using System.ComponentModel.DataAnnotations;
using Qadam.Models.Common;

namespace Qadam.ViewModels.Learning;

public sealed class TopicInputModel
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Тақырып атауын енгізіңіз."), StringLength(180, ErrorMessage = "Атау 180 таңбадан аспауы керек."), Display(Name = "Тақырып атауы")]
    public string Title { get; set; } = string.Empty;
    [StringLength(1000, ErrorMessage = "Сипаттама 1000 таңбадан аспауы керек."), Display(Name = "Сипаттама")]
    public string? Description { get; set; }
}

public sealed class ResourceInputModel
{
    public int Id { get; set; }
    public int TopicId { get; set; }
    [Required(ErrorMessage = "Материал атауын енгізіңіз."), StringLength(180, ErrorMessage = "Атау 180 таңбадан аспауы керек."), Display(Name = "Атауы")]
    public string Title { get; set; } = string.Empty;
    [Display(Name = "Түрі")]
    public ResourceType Type { get; set; }
    [StringLength(24000, ErrorMessage = "Мазмұн 24000 таңбадан аспауы керек."), Display(Name = "Мазмұны")]
    public string? Content { get; set; }
    [StringLength(2048, ErrorMessage = "URL тым ұзын."), Display(Name = "Сыртқы URL (http/https)")]
    public string? ExternalUrl { get; set; }
    [Display(Name = "Міндетті материал (прогреске есептеледі)")]
    public bool IsRequired { get; set; } = true;
}
