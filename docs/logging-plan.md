# خطة اللوجز (PMS)

تاريخ: 2026-12-21 · الحالة: **اتوافق عليها 2026-12-21** (مصطفى: "موافق على الخطة كلها": ملفات + Seq، أخطاء ما قبل الدخول متتبعتش، رقم المشكلة للمستخدم، 30 يوم، عتبة 2 ثانية) · **اتنفذت** على branch `claude/project-thread-oedr9x`.

## اتنفذ إزاى (فروق عن الخطة)
- `StoreId` مش على كل سطر: التوكن مفيهوش الفرع (بيتقرا من الداتابيز)، فالفرع بيظهر فى أسطر البيع والمزامنة بس. `TenantId` و `UserId` و `Role` على كل سطر.
- أخطاء المتصفح وهو بباسورد مؤقت متتبعتش (زى قبل الدخول)، عشان قاعدة "الباسورد المؤقت بيفتح 3 طلبات بس" تفضل زى ما هى.
- رسالة الخطأ للمستخدم مفتاح جديد `errors.COMMON.UNEXPECTED_WITH_REFERENCE` بدل param على `UNEXPECTED`، عشان من غير رقم الرسالة القديمة تفضل زى ما هى.
- مشكلة كانت موجودة واتصلحت: الـ middleware كان بيسجل رسالة الاستثناء، ودى فى أخطاء العملا فيها التليفون والإيميل (`CUSTOMER.PHONE_TAKEN`). دلوقتى بيتسجل الكود بس.
- الـ rate limiter بقى بعد الـ authentication (عشان حد البلاغات يبقى لكل مستخدم)؛ حد الدخول لسه لكل IP زى ما كان.

## إزاى تقرا اللوجز
- **من غير أى إعداد:** الكونسول + `src/Backend/PMS.Api/App_Data/logs/pms-YYYYMMDD.json` (سطر JSON لكل حدث).
- **Seq محلياً:** `docker run -d --name seq -e ACCEPT_EULA=Y -e SEQ_FIRSTRUN_NOAUTHENTICATION=true -p 5341:80 datalust/seq` وبعدين `dotnet user-secrets set "Diagnostics:SeqUrl" "http://localhost:5341" --project src/Backend/PMS.Api` وافتح http://localhost:5341.
- **على البرودكشن:** نفس الإعداد بـ env vars (`Diagnostics__SeqUrl`, `Diagnostics__SeqApiKey`)، وSeq بباسورد أدمن (`SEQ_FIRSTRUN_ADMINPASSWORD`) مش من غير authentication.
- **بحث:** `CorrelationId = 'ab12cd34ef56'` (الرقم اللى المستخدم بعته) · `TenantId = '...'` · `@Level = 'Error'` · `StatusCode >= 500` · `Elapsed > 2000`.

الهدف: لما حاجة تبوظ على البرودكشن نعرف **إيه حصل، لمين، فى أنهى فرع، وإمتى**، من غير ما نسجل باسوردات أو توكنات أو بيانات العملا. كل الأدوات مجانية.

## 1) الوضع الحالى (اتراجع فى الكود على master `1927f9a`)

| الحتة | الموجود | المشكلة |
|---|---|---|
| Serilog | `ProgramDiExtensions.ConfigureSerilog` بيكتب على الـ Console بس | مفيش أى حاجة بتتحفظ. لو السيرفر اتقفل أو الكونسول اتمسح، اللوج راح. |
| Seq | الباكدج `Serilog.Sinks.Seq` متضافة فى `PMS.Api.csproj` | **مش متوصلة** (مفيش `WriteTo.Seq`). الدوكيومنتيشن (`PMS Rules.md`, `Tech Stack.md`) بتقول "Serilog + Seq" وده مش حقيقى. |
| مستويات اللوج | قسم `Serilog` موجود فى `appsettings.Development.json` بس | على البرودكشن مفيش قسم `Serilog` ← كل لوجز `Microsoft.AspNetCore` و EF على Information (زحمة). قسم `Logging` فى `appsettings.json` Serilog مش بيقراه أصلاً. |
| الطلبات | مفيش request logging | مش هتعرف أنهى endpoint بطيء ولا كام طلب رجع 500. |
| الأخطاء | `ExceptionHandlingMiddleware` بيسجل كل استثناء | أخطاء عادية (validation، قاعدة بيزنس) بتتسجل **Warning بالـ stack trace كامل** ← اللوج يتملى ضوضاء والمشكلة الحقيقية تضيع. الـ 500 بيرجع للمستخدم "حصل خطأ" من غير أى رقم يقدر يبعتهولك. |
| السياق | `Enrich.FromLogContext()` بس | مفيش tenant ولا user ولا فرع ولا correlation id على أى سطر ← مستحيل تعرف المشكلة دى عند أنهى عميل. |
| الدخول والصلاحيات | 403/401 بيتسجلوا من الـ middleware | محاولات دخول غلط مش بتتسجل خالص. الـ rate limiter لما يرفض (429) مبيسجلش حاجة. |
| مزامنة الأوفلاين | `SyncOfflineSalesCommandHandler` | **البيعة المرفوضة مش بتتسجل خالص** ← بيعة اترفضت على الجهاز والسيرفر ميعرفش. |
| الفرونت | `console.error` فى التقارير، `console.warn` لمفتاح ترجمة ناقص | مفيش `ErrorHandler` عام، وأخطاء المتصفح **مبتوصلش السيرفر أبداً**. |
| بيانات حساسة | مفيش `EnableSensitiveDataLogging` ولا `IncludeErrorDetail` (كويس) | مفيش أى قاعدة أو تيست بيمنع حد يسجل body أو هيدر `Authorization` بعدين. |

## 2) القرارات المقترحة

### أ) اللوجز بتروح فين على البرودكشن (محتاج قرارك)
مفيش سيرفر برودكشن ولا CD لسه، فالإعداد كله من الـ config والافتراضى يشتغل على أى سيرفر:

| الاختيار | إزاى تقرا اللوج | التكلفة | رأيى |
|---|---|---|---|
| **1. ملفات JSON + Seq على نفس السيرفر** | Seq: صفحة ويب فيها بحث وفلترة (`TenantId = ...`, `StatusCode >= 500`) وتنبيهات | مجانى (رخصة Seq Individual لمستخدم واحد، Docker image واحدة) | **ده اللى أنصح بيه.** الملفات احتياطى لو Seq وقع. |
| 2. ملفات JSON بس | تفتح الملف أو تدور فيه بـ `grep`/`jq` | مجانى | أبسط، بس البحث صعب لما الحجم يكبر. |
| 3. Grafana Loki + Grafana | داشبورد Grafana | مجانى (self-hosted) | تقيل على مشروع لسه بيبدأ. ممكن بعدين. |

- **الكونسول** يفضل شغال دايماً (Docker و IIS بيلموه).
- **الملف**: `logs/pms-YYYYMMDD.json` (compact JSON)، ملف جديد كل يوم أو كل 50 MB، ونحتفظ بـ **30 يوم** (قابل للتغيير من الـ config).
- **Seq** يشتغل بس لو `Serilog:SeqUrl` متحدد (و `Serilog:SeqApiKey` لو موجود يبقى secret فى user-secrets / env var). لو مش متحدد، مفيش Seq ومفيش أخطاء. الاحتفاظ فى Seq: 30 يوم (بيتظبط من شاشة Seq).

### ب) كل سطر لوج عليه سياق
- `CorrelationId`: لو الطلب جاى بهيدر `X-Correlation-Id` (حروف وأرقام، أقصاه 64) نستخدمه، غير كده نولّد واحد. بيرجع فى هيدر الرد **وفى جسم أى رد خطأ** (`traceId` فى `ApiResponse`).
- `TenantId`, `UserId`, `StoreId` (فرع الكاشير لو مربوط بفرع), `Role` من التوكن. **مش** الإيميل ولا الاسم.
- `RequestPath` (من غير query string)، `RequestMethod`، `Environment`، `MachineName`، `AppVersion`.

### ج) إيه اللى يتسجل وبأى مستوى

| الحدث | المستوى | التفاصيل |
|---|---|---|
| كل طلب (سطر واحد) | Information | method، الـ route template، status، المدة بالمللى ثانية |
| طلب أبطأ من **2 ثانية** (قابل للتغيير) | Warning | نفس السطر بس Warning عشان يبان |
| 500 / استثناء مش متوقع | Error | بالـ stack trace كامل + الـ correlation id |
| validation / قاعدة بيزنس / not found (400، 404) | Information | الكود بس (`SALE.ZERO_TOTAL`)، **من غير stack trace** |
| 409 تعارض | Warning | الكود |
| 401 / 403 (`AUTH.FORBIDDEN`, `AUTH.STORE_NOT_ALLOWED`) | Warning | نوع الطلب + الصلاحية الناقصة + UserId |
| دخول فشل | Warning | السبب (كود) + UserId لو الحساب موجود + IP. **مش** الإيميل اللى اتكتب ولا الباسورد |
| دخول نجح، تسجيل tenant جديد، تغيير/إعادة تعيين باسورد، تفعيل/إيقاف مستخدم | Information | UserId, TenantId بس |
| 429 من الـ rate limiter | Warning | IP + الـ endpoint |
| مزامنة أوفلاين | Information (ملخص) | عدد synced / duplicate / rejected / flagged للدفعة |
| بيعة أوفلاين اترفضت | Warning | sale id، الفرع، كود الرفض |
| بيعة أوفلاين اتعلّمت للمراجعة | Information | sale id، الأسباب (`SaleReviewReasons`) |
| خطأ فى المتصفح (من الفرونت) | Warning | الرسالة، الـ stack (مقصوص)، الصفحة (route)، اللغة، المتصفح، الـ correlation id لآخر طلب فشل |
| فشل إرسال إيميل | Error | (موجود فى `AccountEmails`، هتأكد إنه مبيكتبش الإيميل نفسه) |

مستويات المكتبات على البرودكشن: `Microsoft.AspNetCore` = Warning، `Microsoft.EntityFrameworkCore.Database.Command` = Warning، `System.Net.Http` = Warning. الافتراضى Information. كله فى `appsettings.json` (ونقدر نغيره من env var من غير ما نعمل build).

### د) أخطاء الفرونت توصل السيرفر
- `GlobalErrorHandler` (Angular `ErrorHandler`) يمسك أى خطأ مش متمسك + `unhandledrejection`.
- يبعت لـ `POST /api/client-logs` (command `ReportClientErrorsCommand` بـ `[AnyAuthenticatedUser]`): دفعة لحد **20** خطأ، الرسالة لحد 1000 حرف، الـ stack لحد 4000.
- **الخطأ قبل تسجيل الدخول ميتبعتش** (بيفضل فى الكونسول بس)، عشان منفتحش endpoint من غير دخول يقدر أى حد يملى بيه اللوج. (محتاج قرارك.)
- الفرونت يمنع التكرار (نفس الخطأ مرة كل دقيقة)، وأقصى 20 فى الدقيقة؛ وهو أوفلاين يحفظ فى الذاكرة لحد 20 ويبعت لما النت يرجع.
- لما API يرجع 500: رسالة المستخدم تبقى "حصل خطأ غير متوقع. رقم المشكلة: `ab12cd34`" ← تقدر تدور على الرقم ده فى Seq وتلاقى الخطأ فوراً. (`errors.COMMON.UNEXPECTED` بـ param `reference`.)

### هـ) اللى ممنوع يتسجل أبداً
- body الطلب أو الرد، query string، هيدر `Authorization` و `Cookie`.
- باسوردات، JWT، توكنات إعادة تعيين الباسورد، الـ connection string، مفاتيح SMTP/Seq.
- إيميل أو تليفون العميل أو المستخدم، بيانات كارت. (نسجل الـ Ids بس.)
- `EnableSensitiveDataLogging` و `IncludeErrorDetail` يفضلوا مقفولين، وده يتأكد بتيست.
- تيست تكامل بيلقط كل اللوجز (sink فى الذاكرة) ويتأكد إن دخول بباسورد وإيميل معروفين وتوكن، والـ reset، مفيش أى واحد منهم ظهر فى أى سطر.
- قاعدة Semgrep (WARNING) تنبه لو حد كتب `Log*(... Password ...)` أو `Request.Body` فى لوج.

### و) نسخة الديسكتوب (بعدين، الخطة جاهزة ليها)
نفس الإعداد بالظبط؛ نسخة الديسكتوب بس تحدد `Serilog:FilePath` = `%ProgramData%\PMS\logs` ومن غير Seq. زرار "تصدير اللوجز" (zip للدعم) يبقى جزء من مرحلة الديسكتوب، مش دلوقتى.

### برة الخطة دى
OpenTelemetry (traces/metrics)، شاشة لوجز جوه PMS، تنبيهات على الموبايل، سجل التدقيق البيزنس (مين لغى بيعة — موجود فى `InventoryAuditLog` و `SalesOrders`)، تسجيل كل SQL بطىء.

## 3) تفاصيل الكود

**Api**
- `Logging/LoggingSetup.cs` (بدل `ConfigureSerilog`): Console + File (`Serilog.Sinks.File`, `Serilog.Formatting.Compact`) + Seq لو متحدد؛ enrichers.
- `Logging/CorrelationIdMiddleware.cs`: يقرا/يولّد الـ id، يحطه فى `HttpContext.TraceIdentifier` والهيدر و `LogContext`.
- `Logging/RequestContextEnricher` (middleware بعد `UseAuthentication`): `TenantId`, `UserId`, `StoreId`, `Role` فى `LogContext`.
- `UseSerilogRequestLogging` مع `GetLevel` (2 ثانية → Warning، 5xx → Error) و `EnrichDiagnosticContext`، ومن غير query string.
- `ExceptionHandlingMiddleware`: المستويات حسب الجدول، `traceId` فى الرد.
- `AuthRateLimiting.OnRejected`: سطر Warning.
- `Controllers/ClientLogsController` → `ReportClientErrorsCommand`.
- `SharedKernel/Settings/LoggingSettings` (العتبة، المسار، الاحتفاظ، Seq) و `SharedKernel/Common/ApiResponse.TraceId`.

**Application**
- `Features/Diagnostics/ReportClientErrors/` (command + handler + validator) — بيستخدم `ILogger` (Microsoft.Extensions.Logging.Abstractions، مش ASP.NET Core، فاختبارات المعمارية تعدى).
- `Identity/Login`, `RegisterTenant`, `ResetPassword`, `ChangeMyPassword`, `SetUserActive`: أسطر Information/Warning بالـ Ids.
- `Common/Security/AuthorizationBehavior`: Warning لما يرفض (نوع الطلب + الصلاحية).
- `SyncOfflineSales`: الملخص + المرفوض + المتعلّم للمراجعة.
- `Common/Logging/LogLimits` (أطوال القص، حجم الدفعة) — مفيش أرقام فى الكود.

**Frontend**
- `core/logging/global-error-handler.ts`, `core/logging/client-log.service.ts` (تجميع، منع تكرار، buffer أوفلاين).
- `core/api/api.service.ts`: يحفظ `traceId` آخر خطأ.
- `ErrorMessageService`: رسالة الـ 500 فيها رقم المشكلة.
- `app-constants.ts`: الحدود (20، 1000، 4000، دقيقة).

**Packages جديدة (كلها مجانية، open source):** `Serilog.Sinks.File`, `Serilog.Formatting.Compact`, `Serilog.Enrichers.Environment`. (Seq موجودة.) فى التيستس: `Serilog.Sinks.InMemory` أو sink بسيط بنكتبه إحنا (أفضّل نكتبه، من غير باكدج).

## 4) الترجمة
- `errors.COMMON.UNEXPECTED` يتعدل فى `en.json` و `ar.json` ياخد `{{reference}}` (ولو مفيش رقم تفضل الرسالة القديمة).
- مفيش error codes جديدة غير `CLIENT_LOG.*` للـ validator لو احتجنا (هتتترجم فى الملفين).
- مفيش شاشات جديدة ← مفيش تأثير RTL. رقم المشكلة جوه `<bdi>`.

## 5) التيستس
- **Backend unit:** validator الـ client logs (حجم الدفعة، الأطوال)، عتبة البطء، تنضيف الـ correlation id.
- **Backend integration:** (1) كل رد فيه `X-Correlation-Id` وهو نفسه فى سطر اللوج؛ (2) سطر الطلب عليه TenantId و UserId؛ (3) 500 بيرجع `traceId` وسطر Error بنفس الرقم؛ (4) validation = Information من غير stack؛ (5) دخول غلط بيتسجل من غير الإيميل والباسورد؛ (6) **مفيش باسورد/توكن/إيميل فى أى سطر** طول سيناريو دخول + reset؛ (7) بيعة أوفلاين مرفوضة بتتسجل Warning؛ (8) `POST /api/client-logs` من غير دخول = 401، وبدخول بيتسجل، ودفعة أكبر من 20 = 400.
- `RequestAccessMatrixTests` + `RequestAccessConventionTests` للـ command الجديد.
- **Playwright:** خطأ JS فى الصفحة (بنعمله من التيست) يوصل `POST /api/client-logs`؛ رد 500 بيظهر رقم المشكلة بالإنجليزى والعربى.

## 6) الدوكيومنتيشن
`CLAUDE.md` (قسم Logging تحت Key Architectural Rules)، `PMS_Memory/01 Architecture/Backend Architecture.md` + `Frontend Architecture.md` + `Localization.md`، `00 Overview/Tech Stack.md` و `07 Conventions` (تصحيح جملة Seq)، `docs/PMS Rules.md`، `docs/PMS_Unimplemented_Features.md`، `06 Status/Implementation Status.md`، وصف تشغيل Seq محلياً (`docker run datalust/seq`)، وصف `PMS-Project-Status.xlsx` (صف Logging).

## 7) المخاطر والأسئلة
1. **فين اللوجز على البرودكشن؟** أنصح بـ ملفات + Seq (الاختيار 1). ده بيعتمد على إن السيرفر يقدر يشغل Docker (أو Seq على Windows مباشرة). لو الاستضافة managed من غير Docker، Seq يبقى على جهاز تانى أو نكتفى بالملفات.
2. **أخطاء ما قبل الدخول:** أنصح منبعتهاش (مفيش endpoint مفتوح). موافق؟
3. **رقم المشكلة للمستخدم** على الـ 500: أنصح بيه.
4. الاحتفاظ 30 يوم وعتبة البطء 2 ثانية: موافق ولا عاوز أرقام تانية؟
5. IP العميل بيتسجل فى محاولات الدخول الغلط وال 429 بس (ده بيانات شخصية بس محتاجينه للأمان). ورا reverse proxy هيبقى IP الـ proxy لحد ما نفعّل forwarded headers (نفس الملاحظة الموجودة فى `AuthRateLimiting`).
6. حجم الشغل: PR واحد متوسط (باك + فرونت + تيستس).
