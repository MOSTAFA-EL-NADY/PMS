using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GenerateInternalBarcode;

/// <summary>
/// Takes the next number from the tenant's counter and turns it into an internal EAN-13. A code
/// someone already typed in by hand on another item is skipped. Nothing is saved but the counter:
/// the code becomes the item's when the item is saved (the per-tenant unique barcode index still
/// guards that save).
/// </summary>
public class GenerateInternalBarcodeCommandHandler : IRequestHandler<GenerateInternalBarcodeCommand, GeneratedBarcodeDto>
{
    private readonly IReceiptNumberAllocator _numbers;
    private readonly IGenericRepository<ProductVariant> _variants;

    public GenerateInternalBarcodeCommandHandler(IReceiptNumberAllocator numbers, IGenericRepository<ProductVariant> variants)
    {
        _numbers = numbers; _variants = variants;
    }

    public async Task<GeneratedBarcodeDto> Handle(GenerateInternalBarcodeCommand request, CancellationToken ct)
    {
        for (var attempt = 0; attempt < BarcodeLimits.MaxGenerateAttempts; attempt++)
        {
            var sequence = await _numbers.NextInternalBarcodeAsync(ct);
            if (sequence > Ean13.MaxInternalSequence) break;
            var code = Ean13.Internal(sequence);
            if (!await _variants.Query().AnyAsync(v => v.Barcode == code, ct))
                return new GeneratedBarcodeDto { Barcode = code };
        }
        throw new BusinessRuleException(ErrorCodes.Product.BarcodeGenerationFailed, "No free internal barcode could be issued.");
    }
}
