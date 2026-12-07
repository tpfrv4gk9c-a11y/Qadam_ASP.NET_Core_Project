using Qadam.Models.Common;
using Qadam.Models.Identity;

namespace Qadam.Models.Learning;

/// <summary>
/// Курстың тарихи аяқталу фактісі: барлық міндетті жарияланған материалдар аяқталған сәтте бір рет жазылады.
/// Оқытушы кейін материал қосса да, бұл жазба жойылмайды (ағымдағы прогресс бөлек есептеледі).
/// </summary>
public sealed class CourseCompletion : BaseEntity
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser Student { get; set; } = null!;
    public DateTime CompletedAt { get; set; }
    /// <summary>Аяқталу сәтіндегі міндетті жарияланған материалдар саны (тарихи snapshot).</summary>
    public int RequiredResourcesAtCompletion { get; set; }
}
