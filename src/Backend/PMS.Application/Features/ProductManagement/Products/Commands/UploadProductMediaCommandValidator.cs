using FluentValidation;
using PMS.SharedKernel.Settings;

namespace PMS.Application.Features.ProductManagement.Commands;

public class UploadProductMediaCommandValidator : AbstractValidator<UploadProductMediaCommand>
{
    public UploadProductMediaCommandValidator(FileStorageSettings settings)
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty();

        RuleFor(x => x.Length)
            .GreaterThan(0).WithMessage("File is empty.")
            .LessThanOrEqualTo(settings.MaxFileSizeBytes)
            .WithMessage($"File exceeds the {settings.MaxFileSizeBytes / (1024 * 1024)} MB limit.");

        RuleFor(x => x.ContentType)
            .Must(t => settings.AllowedContentTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Unsupported file type. Allowed: {string.Join(", ", settings.AllowedContentTypes)}.");
    }
}
