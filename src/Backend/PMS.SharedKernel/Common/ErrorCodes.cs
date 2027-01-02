namespace PMS.SharedKernel.Common;

/// <summary>
/// Catalogue of every error code the API can return. Each value is a translation key the frontend
/// must define in <c>assets/i18n/{lang}.json</c> under <c>errors</c> — adding a code here without a
/// translation shows the generic fallback. Codes are a public contract: rename only with the UI.
/// </summary>
public static class ErrorCodes
{
    public static class Common
    {
        public const string Unexpected = "COMMON.UNEXPECTED";
        public const string ConcurrencyConflict = "COMMON.CONCURRENCY_CONFLICT";
        /// <summary>Another save made at the same moment holds a value that must be unique (409). Retrying shows which.</summary>
        public const string Duplicate = "COMMON.DUPLICATE";
        public const string MalformedRequest = "COMMON.MALFORMED_REQUEST";
        /// <summary>Too many sign-in requests from this address; try again later (429). Param: seconds.</summary>
        public const string TooManyRequests = "COMMON.TOO_MANY_REQUESTS";
        /// <summary>Not an IANA time zone id this server knows (e.g. "Africa/Cairo"). Param: timeZone.</summary>
        public const string InvalidTimeZone = "COMMON.INVALID_TIMEZONE";
        /// <summary>A bulk list's <c>cursor</c> is not one the API handed out (400).</summary>
        public const string InvalidCursor = "COMMON.INVALID_CURSOR";
    }

    /// <summary>Generic field rules produced by FluentValidation's built-in validators.</summary>
    public static class Validation
    {
        public const string Required = "VALIDATION.REQUIRED";
        public const string MustBeEmpty = "VALIDATION.MUST_BE_EMPTY";
        public const string MaxLength = "VALIDATION.MAX_LENGTH";
        public const string MinLength = "VALIDATION.MIN_LENGTH";
        public const string ExactLength = "VALIDATION.EXACT_LENGTH";
        public const string LengthRange = "VALIDATION.LENGTH_RANGE";
        public const string Email = "VALIDATION.EMAIL";
        public const string GreaterThan = "VALIDATION.GREATER_THAN";
        public const string GreaterThanOrEqual = "VALIDATION.GREATER_THAN_OR_EQUAL";
        public const string LessThan = "VALIDATION.LESS_THAN";
        public const string LessThanOrEqual = "VALIDATION.LESS_THAN_OR_EQUAL";
        public const string Equal = "VALIDATION.EQUAL";
        public const string NotEqual = "VALIDATION.NOT_EQUAL";
        public const string Between = "VALIDATION.BETWEEN";
        public const string InvalidOption = "VALIDATION.INVALID_OPTION";
        public const string InvalidFormat = "VALIDATION.INVALID_FORMAT";
        public const string Precision = "VALIDATION.PRECISION";
        public const string Invalid = "VALIDATION.INVALID";
    }

    public static class Auth
    {
        public const string InvalidCredentials = "AUTH.INVALID_CREDENTIALS";
        public const string EmailTaken = "AUTH.EMAIL_TAKEN";
        public const string InvalidToken = "AUTH.INVALID_TOKEN";
        public const string UserNotFound = "AUTH.USER_NOT_FOUND";
        /// <summary>The signed-in user's role lacks the permission the request needs (403). Param: permission.</summary>
        public const string Forbidden = "AUTH.FORBIDDEN";
        /// <summary>The user was disabled; their token stops working on the next request (401).</summary>
        public const string UserDisabled = "AUTH.USER_DISABLED";
        /// <summary>The password was changed or reset since this token was issued; sign in again (401).</summary>
        public const string SessionChanged = "AUTH.SESSION_CHANGED";
        /// <summary>The user has a temporary password and must change it before anything else (403).</summary>
        public const string PasswordChangeRequired = "AUTH.PASSWORD_CHANGE_REQUIRED";
        /// <summary>A cashier tied to one branch tried to sell at another (403). Param: storeId.</summary>
        public const string StoreNotAllowed = "AUTH.STORE_NOT_ALLOWED";
        /// <summary>A password-reset link that is wrong, expired, already used or replaced by a newer one.</summary>
        public const string ResetTokenInvalid = "AUTH.RESET_TOKEN_INVALID";
        /// <summary>The current password given to change it is wrong.</summary>
        public const string WrongPassword = "AUTH.WRONG_PASSWORD";
        /// <summary>The new password is the same as the current one.</summary>
        public const string PasswordUnchanged = "AUTH.PASSWORD_UNCHANGED";
        /// <summary>
        /// The business was suspended by PMS: sign-in is refused (403, only after the right password)
        /// and a signed-in user is signed out on their next request (401).
        /// </summary>
        public const string TenantSuspended = "AUTH.TENANT_SUSPENDED";
    }

    public static class User
    {
        public const string UnsupportedLanguage = "USER.UNSUPPORTED_LANGUAGE";
        public const string NotFound = "USER.NOT_FOUND";
        /// <summary>Another account already uses this email. Param: email.</summary>
        public const string EmailTaken = "USER.EMAIL_TAKEN";
        /// <summary>The change would leave the organization without an active Admin.</summary>
        public const string LastAdmin = "USER.LAST_ADMIN";
        public const string CannotDisableSelf = "USER.CANNOT_DISABLE_SELF";
        /// <summary>The signed-in user may not give or manage this role (a manager handles cashiers only). Param: role.</summary>
        public const string RoleNotAllowed = "USER.ROLE_NOT_ALLOWED";
        /// <summary>A cashier works at one branch, so a branch is required.</summary>
        public const string StoreRequired = "USER.STORE_REQUIRED";
    }

    public static class Role
    {
        /// <summary>Param: role.</summary>
        public const string NotFound = "ROLE.NOT_FOUND";
    }

    public static class Category
    {
        public const string NotFound = "CATEGORY.NOT_FOUND";
        public const string AttributeNotFound = "CATEGORY.ATTRIBUTE_NOT_FOUND";
        public const string AttributeKeyRequired = "CATEGORY.ATTRIBUTE_KEY_REQUIRED";
        /// <summary>Two attributes of one new category normalize to the same key. Param: key.</summary>
        public const string DuplicateAttribute = "CATEGORY.DUPLICATE_ATTRIBUTE";
        /// <summary>An attribute a saved variant uses can't be removed. Param: key.</summary>
        public const string AttributeInUse = "CATEGORY.ATTRIBUTE_IN_USE";
        /// <summary>A category that still holds products or subcategories can't be deleted.</summary>
        public const string InUse = "CATEGORY.IN_USE";
    }

    public static class Product
    {
        public const string NotFound = "PRODUCT.NOT_FOUND";
        public const string VariantRequired = "PRODUCT.VARIANT_REQUIRED";
        public const string SkuDuplicateInRequest = "PRODUCT.SKU_DUPLICATE_IN_REQUEST";
        public const string BarcodeDuplicateInRequest = "PRODUCT.BARCODE_DUPLICATE_IN_REQUEST";
        public const string SkuTaken = "PRODUCT.SKU_TAKEN";
        public const string BarcodeTaken = "PRODUCT.BARCODE_TAKEN";
        /// <summary>No free internal barcode could be issued (every candidate was taken, or the sequence ran out).</summary>
        public const string BarcodeGenerationFailed = "PRODUCT.BARCODE_GENERATION_FAILED";
        /// <summary>A product's status is "active" or "draft". Param: status.</summary>
        public const string InvalidStatus = "PRODUCT.INVALID_STATUS";
    }

    public static class Media
    {
        public const string NotFound = "MEDIA.NOT_FOUND";
        public const string FileMissing = "MEDIA.FILE_MISSING";
        public const string FileEmpty = "MEDIA.FILE_EMPTY";
        public const string FileTooLarge = "MEDIA.FILE_TOO_LARGE";
        public const string UnsupportedType = "MEDIA.UNSUPPORTED_TYPE";
        public const string InvalidPath = "MEDIA.INVALID_PATH";
    }

    public static class Promotion
    {
        public const string NotFound = "PROMOTION.NOT_FOUND";
        public const string InvalidType = "PROMOTION.INVALID_TYPE";
        public const string InvalidScope = "PROMOTION.INVALID_SCOPE";
        public const string InvalidPeriod = "PROMOTION.INVALID_PERIOD";
        public const string TargetRequired = "PROMOTION.TARGET_REQUIRED";
        public const string InvalidBuyGet = "PROMOTION.INVALID_BUY_GET";
        public const string InvalidValue = "PROMOTION.INVALID_VALUE";
    }

    public static class Discount
    {
        public const string ExceedsPrice = "DISCOUNT.EXCEEDS_PRICE";
        /// <summary>A typed line discount would make the item free; only buy-X-get-Y may (decision 2026-12-16).</summary>
        public const string FreeItem = "DISCOUNT.FREE_ITEM";
        /// <summary>Discounts together would bring the sale to zero.</summary>
        public const string FreeSale = "DISCOUNT.FREE_SALE";
        public const string InvalidKind = "DISCOUNT.INVALID_KIND";
        public const string InvalidValue = "DISCOUNT.INVALID_VALUE";
        /// <summary>A manual discount above the tenant's limit, by a user without pos.discount.unlimited. Param: max (percent).</summary>
        public const string AboveLimit = "DISCOUNT.ABOVE_LIMIT";
        /// <summary>The manual discount limit in Settings must be above 0 and below 100. Param: max.</summary>
        public const string LimitInvalid = "DISCOUNT.LIMIT_INVALID";
    }

    public static class Inventory
    {
        public const string QuantityZero = "INVENTORY.QUANTITY_ZERO";
        public const string NegativeStock = "INVENTORY.NEGATIVE_STOCK";
        public const string NotStocked = "INVENTORY.NOT_STOCKED";
        public const string InsufficientStock = "INVENTORY.INSUFFICIENT_STOCK";
        public const string SameStoreTransfer = "INVENTORY.SAME_STORE_TRANSFER";
        public const string TransferItemsRequired = "INVENTORY.TRANSFER_ITEMS_REQUIRED";
        public const string ReorderPointNegative = "INVENTORY.REORDER_POINT_NEGATIVE";
        /// <summary>One item appears twice in a transfer; list it once with the total quantity.</summary>
        public const string DuplicateTransferItem = "INVENTORY.DUPLICATE_TRANSFER_ITEM";
        /// <summary>The item to stock doesn't exist (or isn't this tenant's).</summary>
        public const string VariantNotFound = "INVENTORY.VARIANT_NOT_FOUND";
    }

    public static class Pos
    {
        /// <summary>A scanned/typed barcode or SKU matched no sellable variant. Param: code.</summary>
        public const string ItemNotFound = "POS.ITEM_NOT_FOUND";
    }

    public static class Sale
    {
        public const string EmptyCart = "SALE.EMPTY_CART";
        /// <summary>A cart item was deactivated, drafted or deleted since it was added.</summary>
        public const string ItemNotSellable = "SALE.ITEM_NOT_SELLABLE";
        /// <summary>Params: sku, available, requested.</summary>
        public const string InsufficientStock = "SALE.INSUFFICIENT_STOCK";
        public const string NotFound = "SALE.NOT_FOUND";
        /// <summary>Only a Completed sale can be voided. Param: status (order status code).</summary>
        public const string NotVoidable = "SALE.NOT_VOIDABLE";
        /// <summary>The void window has passed — take a return instead. Param: hours.</summary>
        public const string VoidWindowExpired = "SALE.VOID_WINDOW_EXPIRED";
        /// <summary>An offline sale names a variant that doesn't exist (for this tenant). Param: variantId.</summary>
        public const string UnknownItem = "SALE.UNKNOWN_ITEM";
        /// <summary>An offline sale names a cashier who isn't a user of this tenant.</summary>
        public const string UnknownCashier = "SALE.UNKNOWN_CASHIER";
        /// <summary>Too many offline sales in one sync request. Param: max.</summary>
        public const string SyncBatchTooLarge = "SALE.SYNC_BATCH_TOO_LARGE";
        /// <summary>The same sale id appears twice in one sync request.</summary>
        public const string SyncDuplicateId = "SALE.SYNC_DUPLICATE_ID";
        /// <summary>Collecting the rest of a sale that owes nothing.</summary>
        public const string AlreadyPaid = "SALE.ALREADY_PAID";
        /// <summary>Only a completed (or partly returned) sale takes the rest of its payment. Param: status.</summary>
        public const string NotCollectable = "SALE.NOT_COLLECTABLE";
    }

    public static class Return
    {
        public const string NotFound = "RETURN.NOT_FOUND";
        /// <summary>Only a Completed or PartiallyReturned sale takes a return. Param: status (order status code).</summary>
        public const string SaleNotReturnable = "RETURN.SALE_NOT_RETURNABLE";
        /// <summary>The sale is older than the return window. Param: days.</summary>
        public const string WindowExpired = "RETURN.WINDOW_EXPIRED";
        /// <summary>A return line names a line that isn't on this sale. Param: lineId.</summary>
        public const string LineNotInSale = "RETURN.LINE_NOT_IN_SALE";
        /// <summary>More units than are left to return on a line. Params: sku, sold, returned, requested.</summary>
        public const string QuantityExceedsRemaining = "RETURN.QUANTITY_EXCEEDS_REMAINING";
        public const string LinesRequired = "RETURN.LINES_REQUIRED";
        /// <summary>The same sale line appears twice in one return.</summary>
        public const string DuplicateLine = "RETURN.DUPLICATE_LINE";
        /// <summary>Unknown reason code. Param: reason.</summary>
        public const string InvalidReason = "RETURN.INVALID_REASON";
        /// <summary>Unknown condition code. Param: condition.</summary>
        public const string InvalidCondition = "RETURN.INVALID_CONDITION";
    }

    public static class Supplier
    {
        public const string NotFound = "SUPPLIER.NOT_FOUND";
        /// <summary>Another supplier has this name (case-insensitive). Param: name.</summary>
        public const string NameTaken = "SUPPLIER.NAME_TAKEN";
        /// <summary>A deactivated supplier can't be put on a purchase order.</summary>
        public const string Inactive = "SUPPLIER.INACTIVE";
    }

    public static class Customer
    {
        public const string NotFound = "CUSTOMER.NOT_FOUND";
        /// <summary>A deactivated customer can't be put on a new sale.</summary>
        public const string Inactive = "CUSTOMER.INACTIVE";
        /// <summary>Another customer has this phone number (same digits). Param: phone.</summary>
        public const string PhoneTaken = "CUSTOMER.PHONE_TAKEN";
        /// <summary>Another customer has this email (ignoring case). Param: email.</summary>
        public const string EmailTaken = "CUSTOMER.EMAIL_TAKEN";
        /// <summary>A customer needs a phone number or an email, to be found again.</summary>
        public const string ContactRequired = "CUSTOMER.CONTACT_REQUIRED";
        /// <summary>The phone number has no digits.</summary>
        public const string PhoneInvalid = "CUSTOMER.PHONE_INVALID";
    }

    public static class Loyalty
    {
        /// <summary>A manual adjustment of zero points changes nothing.</summary>
        public const string AdjustmentZero = "LOYALTY.ADJUSTMENT_ZERO";
        /// <summary>Money per point must be above zero and at most the limit. Param: max.</summary>
        public const string AmountPerPointInvalid = "LOYALTY.AMOUNT_PER_POINT_INVALID";
        /// <summary>Tier thresholds must rise: 0 &lt; silver &lt; gold &lt; platinum ≤ the limit. Param: max.</summary>
        public const string ThresholdsOrder = "LOYALTY.THRESHOLDS_ORDER";
        /// <summary>The money value of one point must be above zero and at most the limit, 4 decimals. Param: max.</summary>
        public const string PointValueInvalid = "LOYALTY.POINT_VALUE_INVALID";
        /// <summary>The fewest points per sale must be 1 or more, at most the limit. Param: max.</summary>
        public const string MinRedeemInvalid = "LOYALTY.MIN_REDEEM_INVALID";
        /// <summary>Paying with points is switched off (or loyalty is).</summary>
        public const string RedemptionDisabled = "LOYALTY.REDEMPTION_DISABLED";
        /// <summary>Fewer points than the tenant's minimum. Param: min.</summary>
        public const string BelowMinRedeem = "LOYALTY.BELOW_MIN_REDEEM";
        /// <summary>The customer has fewer points than asked. Params: balance, points.</summary>
        public const string InsufficientPoints = "LOYALTY.INSUFFICIENT_POINTS";
    }

    public static class Purchase
    {
        public const string NotFound = "PURCHASE.NOT_FOUND";
        /// <summary>Only a draft can be edited. Param: status.</summary>
        public const string NotEditable = "PURCHASE.NOT_EDITABLE";
        /// <summary>The action isn't allowed in the order's current status. Param: status.</summary>
        public const string InvalidStatus = "PURCHASE.INVALID_STATUS";
        public const string NoLines = "PURCHASE.NO_LINES";
        /// <summary>The same variant appears twice on one order.</summary>
        public const string DuplicateVariant = "PURCHASE.DUPLICATE_VARIANT";
        /// <summary>A line names a variant that doesn't exist or is inactive. Param: variantId.</summary>
        public const string VariantNotFound = "PURCHASE.VARIANT_NOT_FOUND";
        /// <summary>The destination store is inactive or missing.</summary>
        public const string StoreInactive = "PURCHASE.STORE_INACTIVE";
        /// <summary>More units than are still to come. Params: sku, ordered, received, requested.</summary>
        public const string OverReceipt = "PURCHASE.OVER_RECEIPT";
        /// <summary>A receipt line names a line that isn't on this order. Param: lineId.</summary>
        public const string LineNotOnOrder = "PURCHASE.LINE_NOT_ON_ORDER";
        /// <summary>A received cost differs from the order and no note explains it. Param: sku.</summary>
        public const string NoteRequired = "PURCHASE.NOTE_REQUIRED";
        public const string CloseReasonRequired = "PURCHASE.CLOSE_REASON_REQUIRED";
        /// <summary>The same order line appears twice in one receipt.</summary>
        public const string DuplicateLine = "PURCHASE.DUPLICATE_LINE";
        /// <summary>Unknown status filter. Param: status.</summary>
        public const string InvalidStatusFilter = "PURCHASE.INVALID_STATUS_FILTER";
        /// <summary>Drafts and cancelled orders can't be paid. Param: status.</summary>
        public const string NotPayable = "PURCHASE.NOT_PAYABLE";
        /// <summary>A payment is more than what's left to pay. Params: remaining, amount.</summary>
        public const string PaymentExceedsRemaining = "PURCHASE.PAYMENT_EXCEEDS_REMAINING";
        /// <summary>An order with payments can't be cancelled. Param: paid.</summary>
        public const string HasPayments = "PURCHASE.HAS_PAYMENTS";
        /// <summary>Param: paymentId.</summary>
        public const string PaymentNotFound = "PURCHASE.PAYMENT_NOT_FOUND";
        public const string PaymentAlreadyRemoved = "PURCHASE.PAYMENT_ALREADY_REMOVED";
        /// <summary>The payment date is in the future.</summary>
        public const string PaymentDateInFuture = "PURCHASE.PAYMENT_DATE_IN_FUTURE";
        /// <summary>Unknown payment status filter. Param: paymentStatus.</summary>
        public const string InvalidPaymentStatusFilter = "PURCHASE.INVALID_PAYMENT_STATUS_FILTER";
        /// <summary>This supplier's invoice number is already recorded. Param: number.</summary>
        public const string InvoiceNumberTaken = "PURCHASE.INVOICE_NUMBER_TAKEN";
        /// <summary>No active item has this barcode or SKU (scan on a purchase invoice). Param: code.</summary>
        public const string ItemNotFound = "PURCHASE.ITEM_NOT_FOUND";
        /// <summary>A new selling price names an item that isn't on the invoice. Param: variantId.</summary>
        public const string PriceUpdateNotOnInvoice = "PURCHASE.PRICE_UPDATE_NOT_ON_INVOICE";
        /// <summary>The same item has two new selling prices on one invoice.</summary>
        public const string DuplicatePriceUpdate = "PURCHASE.DUPLICATE_PRICE_UPDATE";
        /// <summary>A new selling price must be more than zero.</summary>
        public const string PriceUpdateInvalid = "PURCHASE.PRICE_UPDATE_INVALID";
        /// <summary>An imported file has more rows than one import may match. Param: max.</summary>
        public const string ImportTooManyRows = "PURCHASE.IMPORT_TOO_MANY_ROWS";
        /// <summary>An imported row has no supplier code, barcode or SKU to match by. Param: row (1-based).</summary>
        public const string ImportRowNoCode = "PURCHASE.IMPORT_ROW_NO_CODE";
        /// <summary>A supplier item code names an item that isn't on the invoice. Param: variantId.</summary>
        public const string SupplierCodeNotOnInvoice = "PURCHASE.SUPPLIER_CODE_NOT_ON_INVOICE";
        /// <summary>The same supplier item code appears twice on one invoice. Param: code.</summary>
        public const string DuplicateSupplierCode = "PURCHASE.DUPLICATE_SUPPLIER_CODE";
    }

    public static class Payment
    {
        public const string Required = "PAYMENT.REQUIRED";
        /// <summary>Unknown method code. Param: method.</summary>
        public const string InvalidMethod = "PAYMENT.INVALID_METHOD";
        /// <summary>The business turned this method off (Settings → Payment methods). Param: method.</summary>
        public const string MethodDisabled = "PAYMENT.METHOD_DISABLED";
        /// <summary>Payments don't add up to the order total. Params: expected, paid.</summary>
        public const string AmountMismatch = "PAYMENT.AMOUNT_MISMATCH";
        /// <summary>Cash handed over is less than the cash amount. Params: amount, tendered.</summary>
        public const string TenderTooLow = "PAYMENT.TENDER_TOO_LOW";
        /// <summary>Tendered amount sent for a card/wallet payment.</summary>
        public const string TenderNotCash = "PAYMENT.TENDER_NOT_CASH";
        /// <summary>Points can't be spent offline (the balance can't be checked).</summary>
        public const string PointsOffline = "PAYMENT.POINTS_OFFLINE";
        /// <summary>Paying with points needs the sale's customer.</summary>
        public const string PointsNeedCustomer = "PAYMENT.POINTS_NEED_CUSTOMER";
        /// <summary>A points tender needs a whole number of points above zero, once per sale, with no tender/reference.</summary>
        public const string PointsInvalid = "PAYMENT.POINTS_INVALID";
        /// <summary>Money is refunded as cash, card or wallet; points go back by themselves.</summary>
        public const string PointsNotRefundMethod = "PAYMENT.POINTS_NOT_REFUND_METHOD";
        /// <summary>A sale paid in part (the rest owed) needs a registered customer on it.</summary>
        public const string PartialNeedsCustomer = "PAYMENT.PARTIAL_NEEDS_CUSTOMER";
        /// <summary>The rest of a sale is collected in cash, card or wallet, not points.</summary>
        public const string PointsNotCollectMethod = "PAYMENT.POINTS_NOT_COLLECT_METHOD";
    }

    public static class Store
    {
        public const string NotFound = "STORE.NOT_FOUND";
        public const string NameTaken = "STORE.NAME_TAKEN";
        public const string LastActiveStore = "STORE.LAST_ACTIVE_STORE";
        /// <summary>A warehouse holds stock but doesn't sell: the till, its search and its scan refuse it.</summary>
        public const string WarehouseCannotSell = "STORE.WAREHOUSE_CANNOT_SELL";
    }

    public static class Report
    {
        /// <summary>The end of the range is not after its start.</summary>
        public const string InvalidRange = "REPORT.INVALID_RANGE";
        /// <summary>The range is longer than a report covers. Param: maxDays.</summary>
        public const string RangeTooLong = "REPORT.RANGE_TOO_LONG";
        /// <summary>Unknown sort code. Param: sort.</summary>
        public const string InvalidSort = "REPORT.INVALID_SORT";
    }

    public static class Expense
    {
        public const string NotFound = "EXPENSE.NOT_FOUND";
        public const string RecurringNotFound = "EXPENSE.RECURRING_NOT_FOUND";
        /// <summary>Unknown frequency code. Param: frequency.</summary>
        public const string InvalidFrequency = "EXPENSE.INVALID_FREQUENCY";
        /// <summary>A recurring expense ends before it starts.</summary>
        public const string EndBeforeStart = "EXPENSE.END_BEFORE_START";
        /// <summary>An expense a recurring expense created was moved onto a date that recurring expense already has. Param: date.</summary>
        public const string RecurringDateTaken = "EXPENSE.RECURRING_DATE_TAKEN";
    }
    /// <summary>The desktop edition (one shop, one PC). See docs/desktop-implementation-plan.md.</summary>
    public static class Desktop
    {
        /// <summary>Only the desktop edition has this (backups, license, recovery key): the web edition answers 404.</summary>
        public const string NotAvailable = "DESKTOP.NOT_AVAILABLE";
        /// <summary>This PC already has its shop: setup (registration, restore at setup) runs once.</summary>
        public const string SetupAlreadyDone = "DESKTOP.SETUP_ALREADY_DONE";
        /// <summary>There is no email on the desktop edition: the owner uses the recovery key, staff ask the owner.</summary>
        public const string EmailResetUnavailable = "DESKTOP.EMAIL_RESET_UNAVAILABLE";
        /// <summary>The recovery key doesn't match this PC's (or doesn't open this backup).</summary>
        public const string InvalidRecoveryKey = "DESKTOP.INVALID_RECOVERY_KEY";
        /// <summary>The file is not a PMS backup, or it is damaged.</summary>
        public const string BackupInvalid = "DESKTOP.BACKUP_INVALID";
        /// <summary>The backup was made by a newer version of PMS: update first. Param: version.</summary>
        public const string BackupNewerVersion = "DESKTOP.BACKUP_NEWER_VERSION";
        /// <summary>Making the backup failed (disk full, database not running). Details are in the log.</summary>
        public const string BackupFailed = "DESKTOP.BACKUP_FAILED";
        /// <summary>No backup with this name in the backups folder. Param: name.</summary>
        public const string BackupNotFound = "DESKTOP.BACKUP_NOT_FOUND";
        /// <summary>The copy folder (a USB stick) can't be written. Param: folder.</summary>
        public const string BackupFolderUnavailable = "DESKTOP.BACKUP_FOLDER_UNAVAILABLE";
        /// <summary>Restoring failed; the data from before the restore was put back. Details are in the log.</summary>
        public const string RestoreFailed = "DESKTOP.RESTORE_FAILED";
        /// <summary>The backup is larger than a restore accepts. Param: maxMegabytes.</summary>
        public const string BackupTooLarge = "DESKTOP.BACKUP_TOO_LARGE";
    }

    /// <summary>The desktop edition's license (a machine-bound file signed by the seller).</summary>
    public static class License
    {
        /// <summary>The trial is over and there is no license: selling and changes are off; reports and backups still work (403).</summary>
        public const string Required = "LICENSE.REQUIRED";
        /// <summary>The text is not a PMS license file (or is cut short).</summary>
        public const string Invalid = "LICENSE.INVALID";
        /// <summary>A license file, but not signed with the key built into this PMS (another key made it, or it was changed after signing).</summary>
        public const string WrongKey = "LICENSE.WRONG_KEY";
        /// <summary>The license was issued for another PC.</summary>
        public const string OtherMachine = "LICENSE.OTHER_MACHINE";
        /// <summary>The license's end date has passed. Param: expiresAt.</summary>
        public const string Expired = "LICENSE.EXPIRED";
    }

    /// <summary>
    /// The platform admin (PMS.Admin.Api and its app). Translated in the admin app's files
    /// (<c>src/Frontend/projects/admin/public/i18n</c>), not the shops' app.
    /// </summary>
    public static class Platform
    {
        /// <summary>The request isn't one a platform admin's session may send, or it declares no access (403).</summary>
        public const string Forbidden = "PLATFORM.FORBIDDEN";
        /// <summary>The two-factor code is wrong, expired or already used (400).</summary>
        public const string TotpInvalid = "PLATFORM.TOTP_INVALID";
        /// <summary>A code was sent to confirm two-factor setup before the setup was started (400).</summary>
        public const string TotpSetupNotStarted = "PLATFORM.TOTP_SETUP_NOT_STARTED";
        /// <summary>Too many wrong passwords or codes: sign-in is paused. Param: minutes (400).</summary>
        public const string AccountLocked = "PLATFORM.ACCOUNT_LOCKED";
        /// <summary>No shop with this id (404).</summary>
        public const string TenantNotFound = "PLATFORM.TENANT_NOT_FOUND";
        /// <summary>The shop is already suspended (400).</summary>
        public const string TenantAlreadySuspended = "PLATFORM.TENANT_ALREADY_SUSPENDED";
        /// <summary>The shop isn't suspended, so there is nothing to resume (400).</summary>
        public const string TenantNotSuspended = "PLATFORM.TENANT_NOT_SUSPENDED";
        /// <summary>The shop is suspended: its users get no password link until it is resumed (400).</summary>
        public const string TenantSuspended = "PLATFORM.TENANT_SUSPENDED";
        /// <summary>The user is disabled: turn them back on before sending a password link (400).</summary>
        public const string UserInactive = "PLATFORM.USER_INACTIVE";
        /// <summary>This user was sent as many password links this hour as anyone may ask for. Param: max (400).</summary>
        public const string ResetLimitReached = "PLATFORM.RESET_LIMIT_REACHED";
        /// <summary>No plan with this id (404).</summary>
        public const string PlanNotFound = "PLATFORM.PLAN_NOT_FOUND";
        /// <summary>The plan has no price for this billing cycle, or is turned off (400). Param: cycle.</summary>
        public const string CycleUnavailable = "PLATFORM.CYCLE_UNAVAILABLE";
        /// <summary>The shop has no subscription to change (made before subscriptions, or the desktop edition) (400).</summary>
        public const string SubscriptionMissing = "PLATFORM.SUBSCRIPTION_MISSING";
        /// <summary>A shop on a plan with no end (the internal plan) has no period to move (400).</summary>
        public const string SubscriptionHasNoEnd = "PLATFORM.SUBSCRIPTION_HAS_NO_END";
    }

    public static class Subscription
    {
        /// <summary>
        /// The shop's trial or paid period ended, grace days included: only the renewal and support page
        /// opens. Param: endedAt (ISO, UTC) (403).
        /// </summary>
        public const string Expired = "SUBSCRIPTION.EXPIRED";
        /// <summary>The desktop edition has no subscriptions (404).</summary>
        public const string NotAvailable = "SUBSCRIPTION.NOT_AVAILABLE";
    }

    /// <summary>Money a shop sends PMS for its subscription (InstaPay, Vodafone Cash), not a sale's payment.</summary>
    public static class SubscriptionPayment
    {
        /// <summary>A payment with this method and reference was already reported, by this shop or another (400). Param: reference.</summary>
        public const string ReferenceUsed = "SUBSCRIPTION_PAYMENT.REFERENCE_USED";
        /// <summary>The shop already has a payment waiting for PMS to check it (400).</summary>
        public const string PendingExists = "SUBSCRIPTION_PAYMENT.PENDING_EXISTS";
        /// <summary>The payment was already confirmed or rejected. Param: status (400).</summary>
        public const string AlreadyDecided = "SUBSCRIPTION_PAYMENT.ALREADY_DECIDED";
        /// <summary>No payment with this id (404).</summary>
        public const string NotFound = "SUBSCRIPTION_PAYMENT.NOT_FOUND";
        /// <summary>The shop's plan has no price for this billing cycle. Param: cycle (400).</summary>
        public const string CycleUnavailable = "SUBSCRIPTION_PAYMENT.CYCLE_UNAVAILABLE";
        /// <summary>PMS hasn't set up this way of paying yet (no account number). Param: method (400).</summary>
        public const string MethodUnavailable = "SUBSCRIPTION_PAYMENT.METHOD_UNAVAILABLE";
        /// <summary>A shop with no billing cycle (the internal plan) has nothing to pay (400).</summary>
        public const string NothingToPay = "SUBSCRIPTION_PAYMENT.NOTHING_TO_PAY";
    }
}
