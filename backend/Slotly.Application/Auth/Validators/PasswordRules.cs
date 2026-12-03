using FluentValidation;

namespace Slotly.Application.Auth.Validators;

internal static class PasswordRules
{
    /// <summary>W3-T8: en az 8 karakter, büyük/küçük harf ve rakam. Identity ayarlarıyla aynı.</summary>
    public static IRuleBuilderOptions<T, string> SlotlyPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("Parola boş olamaz.")
            .MinimumLength(8).WithMessage("Parola en az 8 karakter olmalı.")
            .MaximumLength(128).WithMessage("Parola en fazla 128 karakter olabilir.")
            .Matches("[A-Z]").WithMessage("Parola en az bir büyük harf içermeli.")
            .Matches("[a-z]").WithMessage("Parola en az bir küçük harf içermeli.")
            .Matches("[0-9]").WithMessage("Parola en az bir rakam içermeli.");
}
