using FluentValidation;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Application.Features.ProductManagement.UploadProductMedia;

public class UploadProductMediaCommandValidator : AbstractValidator<UploadProductMediaCommand>
{
    public UploadProductMediaCommandValidator(FileStorageSettings settings)
    {
        var maxMb = settings.MaxFileSizeBytes / (1024 * 1024);
        var allowed = string.Join(", ", settings.AllowedContentTypes);

        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty();

        RuleFor(x => x.Length)
            .GreaterThan(0).WithMessage("File is empty.").WithErrorCode(ErrorCodes.Media.FileEmpty)
            .LessThanOrEqualTo(settings.MaxFileSizeBytes)
            .WithMessage($"File exceeds the {maxMb} MB limit.")
            .WithErrorCode(ErrorCodes.Media.FileTooLarge)
            .WithState(_ => new Dictionary<string, object?> { ["maxMb"] = maxMb });

        RuleFor(x => x.ContentType)
            .Must(t => settings.AllowedContentTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Unsupported file type. Allowed: {allowed}.")
            .WithErrorCode(ErrorCodes.Media.UnsupportedType)
            .WithState(_ => new Dictionary<string, object?> { ["allowed"] = allowed });
    }
}
