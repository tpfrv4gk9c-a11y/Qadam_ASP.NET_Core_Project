using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Qadam.Models.Common;

public static class EnumExtensions
{
    /// <summary>Enum мәнінің [Display(Name)] атауын қайтарады (UI-да қазақша көрсету үшін).</summary>
    public static string ToDisplay(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
    }

    public static bool IsDefinedValue<TEnum>(this TEnum value) where TEnum : struct, Enum => Enum.IsDefined(value);
}
