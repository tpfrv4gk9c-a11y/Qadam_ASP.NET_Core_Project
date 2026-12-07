using Microsoft.AspNetCore.Identity;

namespace Qadam.Infrastructure;

/// <summary>Identity қателерін қазақ тілінде көрсетеді.</summary>
public sealed class KazakhIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "Белгісіз қате орын алды." };
    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = $"«{email}» email-і бұрын тіркелген." };
    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = $"«{userName}» атауы бұрын тіркелген." };
    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = "Email форматы қате." };
    public override IdentityError InvalidUserName(string? userName) => new() { Code = nameof(InvalidUserName), Description = "Пайдаланушы атауында рұқсат етілмеген таңбалар бар." };
    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "Құпиясөз қате." };
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"Құпиясөз кемінде {length} таңбадан тұруы керек." };
    public override IdentityError PasswordRequiresDigit() => new() { Code = nameof(PasswordRequiresDigit), Description = "Құпиясөзде кемінде бір цифр болуы керек." };
    public override IdentityError PasswordRequiresLower() => new() { Code = nameof(PasswordRequiresLower), Description = "Құпиясөзде кемінде бір кіші латын әрпі болуы керек." };
    public override IdentityError PasswordRequiresUpper() => new() { Code = nameof(PasswordRequiresUpper), Description = "Құпиясөзде кемінде бір бас латын әрпі болуы керек." };
    public override IdentityError PasswordRequiresNonAlphanumeric() => new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "Құпиясөзде кемінде бір арнайы таңба болуы керек." };
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Құпиясөзде кемінде {uniqueChars} әртүрлі таңба болуы керек." };
    public override IdentityError UserAlreadyHasPassword() => new() { Code = nameof(UserAlreadyHasPassword), Description = "Пайдаланушының құпиясөзі бұрын орнатылған." };
    public override IdentityError UserAlreadyInRole(string role) => new() { Code = nameof(UserAlreadyInRole), Description = $"Пайдаланушы «{role}» рөлінде бар." };
    public override IdentityError UserNotInRole(string role) => new() { Code = nameof(UserNotInRole), Description = $"Пайдаланушы «{role}» рөлінде емес." };
    public override IdentityError ConcurrencyFailure() => new() { Code = nameof(ConcurrencyFailure), Description = "Деректер басқа сұраныспен өзгертілді. Бетті жаңартып, қайталаңыз." };
}
