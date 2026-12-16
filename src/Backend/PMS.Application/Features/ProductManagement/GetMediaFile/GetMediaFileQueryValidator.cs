using FluentValidation;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Application.Features.ProductManagement.GetMediaFile;

/// <summary>
/// Only the exact shape storage writes gets through — no dots beyond the extension, no separators,
/// no encoded traversal — so a crafted path is refused before anything touches the disk.
/// </summary>
public class GetMediaFileQueryValidator : AbstractValidator<GetMediaFileQuery>
{
    public GetMediaFileQueryValidator()
    {
        RuleFor(x => x.Folder)
            .Matches(StoredMedia.FolderPattern).WithErrorCode(ErrorCodes.Media.InvalidPath)
            .WithMessage("Invalid media path.");
        RuleFor(x => x.TenantId)
            .NotEmpty().WithErrorCode(ErrorCodes.Media.InvalidPath)
            .WithMessage("Invalid media path.");
        RuleFor(x => x.FileName)
            .Matches(StoredMedia.FileNamePattern).WithErrorCode(ErrorCodes.Media.InvalidPath)
            .WithMessage("Invalid media path.");
    }
}
