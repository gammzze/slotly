using FluentValidation;
using Slotly.Application.Auth.Dtos;

namespace Slotly.Application.Auth.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Ad soyad boş olamaz.")
            .MaximumLength(150).WithMessage("Ad soyad en fazla 150 karakter olabilir.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("E-posta boş olamaz.")
            .MaximumLength(256).WithMessage("E-posta en fazla 256 karakter olabilir.")
            .EmailAddress().WithMessage("Geçerli bir e-posta gir.");

        RuleFor(x => x.Password).SlotlyPassword();

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(30).WithMessage("Telefon en fazla 30 karakter olabilir.");
    }
}
