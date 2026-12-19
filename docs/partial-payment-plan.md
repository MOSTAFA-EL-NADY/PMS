# خطة: الدفع الجزئى فى الكاشير وتقفيل الفاتورة من المبيعات

> حالة: **اتوافق عليها 2026-12-19 واتنفذت** (endpoint التحصيل: `POST /api/pos/orders/{id}/collect`).
> الفرع: `claude/project-thread-yhs3l2` من `master` (470b285، بعد RBAC #41).

## 1. الهدف والنطاق

**اللى هيتعمل**
- شاشة الدفع فى الكاشير: تتشال أزرار المبالغ الجاهزة (30 / 50 / 100) ويفضل زر **"المبلغ بالظبط"** بس.
- يتشال "تقسيم الدفع" بين طرق الفلوس (زر "إضافة دفعة X" اللى بيخلى الباقى يتدفع بطريقة تانية).
- لو العميل دفع أقل من الإجمالى: الكاشير يكتب المبلغ اللى اتدفع، والفاتورة تتسجل **مدفوعة جزئيًا** والباقى عليه.
- الدفع الجزئى **لازم عميل مسجل** على الفاتورة؛ من غير عميل البيع يترفض برسالة واضحة (عربى وإنجليزى) والشاشة تفتح اختيار العميل.
- صفحة المبيعات: عمود/شارة "حالة الدفع" (مدفوعة / مدفوعة جزئيًا + المتبقى)، فلتر بحالة الدفع، وفى تفاصيل الفاتورة زر **"تحصيل المتبقى"** يقفلها "مدفوعة بالكامل".
- التقارير: ملخص المبيعات يضيف "متبقى على العملاء" محسوب من الداتابيز، وتوزيع طرق الدفع يحسب التحصيل فى يوم التحصيل.

**مش فى النطاق**
- كشف حساب العميل / رصيد مديونية على صفحة العميل (ممكن بعدين).
- تحصيل المتبقى على كذا دفعة (التحصيل = المتبقى كله مرة واحدة).
- حد أقصى للمديونية لكل عميل.
- البيع الآجل بالكامل (مدفوع صفر).

## 2. الطريقة

- عمودين جداد على `SalesOrders`: `PaidTotal` و `BalanceDue` (متخزنين عشان الفلتر والمجموع يتحسبوا فى الداتابيز مع الـ pagination).
  حالة الدفع مشتقة: `BalanceDue = 0` → `Paid`، غير كده → `PartiallyPaid`. (الفاتورة الملغية مالهاش حالة دفع.)
- الطلب لازم يقول صراحة إنه دفع جزئى (`PayLater: true`) — السيرفر ميقبلش نقص فى الدفع من غير ما يتطلب، عشان غلطة فى الواجهة متسجلش مديونية.
- التحصيل = `Payment` جديد على نفس الفاتورة (طريقته وتاريخه ومين حصّله)، فالفلوس تفضل فى جدول واحد والتقارير تقراه.
- **البديل اللى رفضته:** جدول "مديونيات" منفصل — تكرار للبيانات ويحتاج مزامنة مع المرتجع والإلغاء.

## 3. تفاصيل الكود

### Domain
- `SalesOrder`: `PaidTotal`, `BalanceDue`; `EnsureFullyPaid()` → `ApplyPayments(bool payLater)`:
  - المدفوع > الإجمالى → `PAYMENT.AMOUNT_MISMATCH` (زى دلوقتى).
  - المدفوع < الإجمالى ومش `payLater` → `PAYMENT.AMOUNT_MISMATCH`.
  - `payLater` من غير عميل → `PAYMENT.PARTIAL_NEEDS_CUSTOMER`.
  - `payLater` والمدفوع = الإجمالى → عادى (مدفوعة).
- `SalesOrder.CollectBalance(method, tendered, reference, userId, now)` → يضيف `Payment` بالمتبقى ويصفّر `BalanceDue`.
  أخطاء: `SALE.ALREADY_PAID`, `SALE.NOT_COLLECTABLE` (ملغية/مرتجعة بالكامل).
- `SalesOrder.Return(...)`: المرتجع يخصم من المتبقى الأول؛ `SalesReturn.CreditedToBalance` جديد = الجزء اللى اتخصم من المديونية، والفلوس اللى ترجع للعميل = `RefundTotal − CreditedToBalance`.
- `PaymentStatus` enum جديد (`Paid`, `PartiallyPaid`) — يطلع للواجهة كـ code.

### Application
- `Features/SalesAndPos/Checkout`: `CheckoutRequest.PayLater`; الـ validator: `PayLater` يحتاج `CustomerId` (`PAYMENT.PARTIAL_NEEDS_CUSTOMER`)؛ الهاندلر ينادى `ApplyPayments`.
- `Features/SalesAndPos/SyncOfflineSales`: نفس القاعدة (البيع الأوفلاين الجزئى بعميل مقبول؛ من غير عميل يتسجل ويتعلم للمراجعة `SaleReviewReasons.PartialWithoutCustomer` لأن الفلوس اتقبضت فعلاً).
- **جديد** `Features/SalesAndPos/CollectSaleBalance/` — `CollectSaleBalanceCommand(Guid OrderId, CollectBalanceRequest)` + Handler + Validator.
  `[RequiresPermission(Permissions.Sales.Collect)]`، الكاشير فى فرعه بس (`StoreBinding`)، ترانزاكشن، `xmin` → 409 لو اتنين حصّلوا فى نفس الوقت.
- `GetSalesOrders`: فلتر `paymentStatus`، والـ DTO فيه `PaidTotal`, `BalanceDue`, `PaymentStatus`.
- `GetSalesOrder` / `SalesOrderProjection`: نفس الحقول + الدفعات بتواريخها.
- `CreateReturn`: يرجع `CreditedToBalance` و`CashRefund` فى الـ DTO.
- `SaleLoyalty.EarnAsync`: النقاط على المدفوع فعلاً؛ والتحصيل يدى نقاط الباقى (قيد جديد فى سجل النقاط).
- `GetSalesSummary`: `OutstandingBalance` (مجموع `BalanceDue` لفواتير الفترة)، وتوزيع طرق الدفع بـ `Payment.PaidAt` بدل تاريخ البيع (عشان التحصيل يظهر فى يومه).

### SharedKernel
- `Permissions.Sales.Collect = "sales.collect"` + `DefaultRolePermissions` (مالك، مدير، كاشير) + migration تدّيها للتينانتس الموجودين + صف فى `RequestAccessMatrixTests`.
- `ErrorCodes`: `PAYMENT.PARTIAL_NEEDS_CUSTOMER`, `PAYMENT.PARTIAL_NOT_ALLOWED_POINTS_ONLY`(لو لزم), `SALE.ALREADY_PAID`, `SALE.NOT_COLLECTABLE`.

### Infrastructure
- Migration: `SalesOrders.PaidTotal`, `SalesOrders.BalanceDue` (backfill: `PaidTotal = TotalAmount`, `BalanceDue = 0`)، `SalesReturns.CreditedToBalance` (0)، index `(TenantID, BalanceDue)` جزئى `WHERE BalanceDue > 0`، صلاحية `sales.collect`.

### Api
- `POST /api/pos/orders/{id}/collect` — body `{ method, tenderedAmount?, reference? }` → `200 ApiResponse<SalesOrderDto>`.
  أخطاء: 404 `SALE.NOT_FOUND`، 400 `SALE.ALREADY_PAID` / `SALE.NOT_COLLECTABLE` / `PAYMENT.*`، 403 `AUTH.FORBIDDEN` / `AUTH.STORE_NOT_ALLOWED`، 409 تعارض.
- `GET /api/pos/orders?paymentStatus=PartiallyPaid`.

### Frontend
- `features/pos`: شيل `quickAmounts()` وزر "إضافة دفعة"؛ المبلغ الأقل من المتبقى = دفع جزئى: سطر "العميل دفع X — المتبقى Y عليه"، زر "إتمام البيع (دفع جزئى)"، ومن غير عميل رسالة + زر "اختيار عميل". النقاط تفضل تتخصم الأول (شريحة دفعة) وبعدها طريقة فلوس واحدة.
- `state/sale-math.ts` + الأوفلاين (`offline-order.ts`): `payLater` يتحفظ ويتزامن.
- الإيصال: سطرين "Paid" و"Balance due" (الإيصال إنجليزى بس).
- `features/sales`: شارة حالة الدفع + المتبقى فى الجدول، فلتر، وفى التفاصيل "المدفوع / المتبقى" وزر "تحصيل المتبقى" (`auth.can('sales.collect')`) يفتح فورم صغير: طريقة الدفع، كاش مستلم والباقى، مرجع.
- `features/returns`: يبين "اتخصم من المتبقى X — يرجع للعميل Y".
- `features/reports`: كارت "متبقى على العملاء".
- `core/auth/screen-permissions.ts`: مفيش تغيير فى الشاشات.

### i18n
- `pos.partial.*`, `sales.paymentStatus.{Paid,PartiallyPaid}`, `sales.collect.*`, `returns.creditedToBalance`, `reports.outstanding`, `permissions.sales.collect`، و`errors.*` للأكواد الجديدة — فى `en.json` و`ar.json`. CSS بخصائص logical بس.

## 4. مسار البيانات والحالات الحدّية
- **تزامن:** التحصيل والمرتجع على نفس الفاتورة → `xmin` يرفض التانى بـ 409 ويعيد المحاولة من الواجهة.
- **إلغاء فاتورة جزئية:** مسموح خلال 24 ساعة زى دلوقتى؛ المتبقى يتصفّر والمرتجع للعميل = اللى دفعه بس.
- **مرتجع:** يخصم من المتبقى الأول؛ لو المرتجع أكبر من المتبقى، الفرق بس يرجع فلوس.
- **أوفلاين:** الجزئى مسموح لو فيه عميل محفوظ على الجهاز (العملاء الأخيرين)؛ النقاط أصلاً أونلاين بس.
- **Multi-tenancy:** كل حاجة على جداول موجودة فيها `TenantID`؛ التحصيل بيقرا الفاتورة بالفلتر العام → فاتورة تينانت تانى = 404.
- **القواعد القديمة:** الخصم مايوصلش 100% والفاتورة الصفر مرفوضة — مفيش تغيير.

## 5. التستات
- Unit: `SalesOrder.ApplyPayments` (كامل / جزئى بعميل / جزئى من غير عميل / زيادة)، `CollectBalance`، `Return` على فاتورة جزئية (أقل وأكبر من المتبقى)، `Void`.
- Integration: checkout جزئى، sync أوفلاين جزئى، collect (نجاح، مدفوعة، تينانت تانى 404، كاشير فرع تانى 403، تحصيلين فى نفس الوقت)، فلتر `paymentStatus` بأكتر من صفحة، `OutstandingBalance` بأكتر من صفحة، النقاط، `RequestAccessMatrixTests`.
- Playwright (en + ar، بيانات عربى): بيع جزئى من غير عميل → رسالة؛ بعميل → يتسجل؛ المبيعات تبين "مدفوعة جزئيًا" → تحصيل → "مدفوعة"؛ الكاشير يشوف زر التحصيل؛ أزرار 30/50/100 اختفت؛ `localization.spec.ts` للديالوج الجديد.

## 6. الدوكيومنتيشن
- `PMS_Memory/03 Features/POS.md`, `Sales.md`, `Returns.md`, `Reports.md`؛ `02 Database/Database Schema.md`؛ `01 Architecture/Localization.md`؛ `06 Status/Implementation Status.md`؛ `docs/` لو فيها وصف الدفع.
- `scripts/build-project-status.py`: صف "Partial payment / balance collection" + تحديث صف Split tender.

## 7. قرارات محتاجة موافقتك (الافتراضى بتاعى بين قوسين)
1. تقسيم الدفع بين كاش وكارت فى نفس الفاتورة: **يتشال** (المبلغ الأقل = دفع جزئى؛ النقاط تفضل).
2. مين يقفل الفاتورة "مدفوعة بالكامل": صلاحية جديدة **للمالك والمدير والكاشير** (الكاشير فى فرعه بس).
3. التحصيل: **المتبقى كله مرة واحدة** بطريقة دفع يختارها.
4. المرتجع على فاتورة جزئية: **يخصم من المتبقى الأول**، والزيادة بس ترجع فلوس.
5. نقاط الولاء: **على المدفوع بس**، والباقى لما يسدد.
6. الأوفلاين: الجزئى **مسموح لو فيه عميل** على الفاتورة.
7. المدفوع لازم **أكبر من صفر**.
