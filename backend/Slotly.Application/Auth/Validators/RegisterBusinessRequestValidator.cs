using FluentValidation;
using Slotly.Application.Auth.Dtos;

namespace Slotly.Application.Auth.Validators;

public class RegisterBusinessRequestValidator : AbstractValidator<RegisterBusinessRequest>
{
    public RegisterBusinessRequestValidator()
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

        RuleFor(x => x.BusinessName)
            .NotEmpty().WithMessage("İşletme adı boş olamaz.")
            .MaximumLength(150).WithMessage("İşletme adı en fazla 150 karakter olabilir.");

        RuleFor(x => x.Slug)
            .NotEmpty().WithMessage("Sayfa adresi (slug) boş olamaz.")
            .Length(3, 100).WithMessage("Sayfa adresi 3 ile 100 karakter arasında olmalı.")
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$")
            .WithMessage("Sayfa adresi yalnızca küçük harf, rakam ve tire içerebilir (örn. ayse-guzellik).");

        RuleFor(x => x.Category)
            .IsInEnum().WithMessage("Geçerli bir işletme kategorisi seç.");
    }
}
