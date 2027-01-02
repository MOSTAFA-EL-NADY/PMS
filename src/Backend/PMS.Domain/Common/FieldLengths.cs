namespace PMS.Domain.Common;

/// <summary>
/// Maximum text lengths, shared by the EF column definitions and the request validators so the
/// database and validation can never disagree. Change a value here (and add a migration when a
/// column changes) — never write the number anywhere else.
/// </summary>
public static class FieldLengths
{
    // Tenancy & identity
    public const int TenantName = 200;
    public const int TenantSlug = 100;
    public const int CurrencyCode = 3; // ISO 4217
    public const int Email = 256;
    /// <summary>Hex SHA-256 of a password-reset token.</summary>
    public const int TokenHash = 64;
    /// <summary>A password-reset token as it arrives in the link (base64url of 32 bytes is 43).</summary>
    public const int ResetToken = 128;
    public const int Phone = 40;
    public const int RoleName = 50;
    /// <summary>Stable role code (<c>RoleCodes</c>).</summary>
    public const int RoleCode = 50;
    /// <summary>A permission key (<c>Permissions</c>), e.g. <c>pos.discount.unlimited</c>.</summary>
    public const int PermissionKey = 64;
    public const int Username = 150;
    public const int PasswordHash = 512;
    public const int LanguageCode = 5;
    /// <summary>An IANA time zone id (e.g. <c>Africa/Cairo</c>; the longest ids are about 32 characters).</summary>
    public const int TimeZone = 64;

    // Platform admin (PMS.Admin.Api)
    public const int AdminName = 150;
    /// <summary>A <c>TenantSuspendReasons</c> code.</summary>
    public const int SuspendReasonCode = 32;
    /// <summary>A platform admin's note on a shop, or on why they suspended or resumed it.</summary>
    public const int AdminNote = 1000;
    /// <summary><c>PlatformNotices.Kind</c> and <c>Key</c> (a tenant id and an ISO instant, or a payment id).</summary>
    public const int NoticeKind = 32;
    public const int NoticeKey = 100;
    /// <summary>A plan's stable code (<c>standard</c>, <c>internal</c>).</summary>
    public const int PlanCode = 32;
    /// <summary>A plan's name, in Arabic or English.</summary>
    public const int PlanName = 100;
    /// <summary>A subscription status or billing cycle code.</summary>
    public const int SubscriptionCode = 16;
    /// <summary>A payment account the platform shows shops: an InstaPay address or a wallet number.</summary>
    public const int PaymentAccount = 100;
    /// <summary>The name on the platform's payment accounts.</summary>
    public const int PaymentAccountName = 150;
    /// <summary>A TOTP secret, encrypted with ASP.NET Data Protection (base64url of the ciphertext).</summary>
    public const int ProtectedSecret = 512;
    /// <summary>A platform audit action code (<c>PlatformAuditActions</c>).</summary>
    public const int AuditAction = 64;
    /// <summary>What an audit entry changed, as a small JSON object (ids and codes, never personal data).</summary>
    public const int AuditDetails = 4000;
    /// <summary>An IPv6 address in text is at most 45 characters.</summary>
    public const int IpAddress = 45;

    // Organization
    public const int StoreName = 200;
    public const int Address = 500;

    // Catalog
    public const int CategoryName = 100;
    public const int AttributeKey = 50;
    public const int AttributeLabel = 100;
    public const int AttributeValue = 100;
    /// <summary>Also the length of the product name snapshotted on each sale line.</summary>
    public const int ProductName = 200;
    public const int ProductDescription = 2000;
    /// <summary>Also the length of the SKU snapshotted on each sale line.</summary>
    public const int Sku = 64;
    public const int Barcode = 64;
    public const int MediaUrl = 1000;
    public const int MediaType = 50;

    // Inventory
    public const int TransferNotes = 500;
    public const int AuditReason = 500;
    public const int AuditReferenceType = 50;

    // Sales
    public const int TaxRateName = 100;
    public const int PaymentReference = 100;
    /// <summary>Settings → Receipts: the extra line under the business name.</summary>
    public const int ReceiptHeaderNote = 200;
    /// <summary>Settings → Receipts: the message at the bottom of the receipt.</summary>
    public const int ReceiptFooterMessage = 300;
    public const int VoidReason = 200;
    public const int ReturnNote = 500;

    // Purchasing
    public const int SupplierName = 200;
    public const int ContactName = 150;
    public const int SupplierNotes = 1000;
    public const int PurchaseOrderNotes = 1000;
    /// <summary>The supplier's own number on a purchase invoice (any format they print).</summary>
    public const int SupplierInvoiceNumber = 50;
    /// <summary>The code a supplier prints for an item on its invoices (learned from imports).</summary>
    public const int SupplierItemCode = 50;
    public const int ReceiptNote = 500;
    public const int CloseReason = 500;
    public const int PaymentNote = 500;

    // Customers & loyalty
    public const int CustomerName = 200;
    public const int CustomerNotes = 1000;
    public const int LoyaltyNote = 200;

    // Expenses
    public const int ExpenseCategory = 100;
    public const int ExpenseNote = 500;

    /// <summary>Free-text search terms on list endpoints.</summary>
    public const int SearchTerm = 200;

    // Pricing
    public const int PromotionName = 200;
    public const int DiscountReason = 200;
}
