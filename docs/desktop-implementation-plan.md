# خطة تنفيذ نسخة الديسكتوب الأوفلاين (نفس الكود بـ build flag)

> **الحالة (22 ديسمبر 2026):** اتوافق عليها بالكامل (القرارات العشرة باقتراحاتها)، واتنفذت كلها فى PR #75 (فى المراجعة، من غير merge). صاحب المشروع طلب تتعمل كل المراحل فى PR واحد من غير ما نستنى #73 و #74.

> اتكتبت على `master` عند `c0a8922` (21 ديسمبر 2026، بعد #65 إلى #72). القرارات اللى اتاخدت أثناء التنفيذ فى آخر الملف.
> القرار الأساسى (21 ديسمبر): **نفس الكود بـ build flag، مش برانش منفصل.**
> الخطة دى بتحل محل جدول المراحل فى `desktop-offline-plan.md`. الملف القديم لسه مرجع للمقارنات (Electron مقابل Tauri، Postgres مقابل SQLite، الموبايل بعدين).

## الملخص فى سطور

- **الباك إند:** binary واحد. الإعداد `Hosting:Mode=Desktop` (من `appsettings.Desktop.json` و environment اسمه `Desktop`) هو اللى بيشغّل الحاجات الخاصة بالديسكتوب. مفيش `#if` فى الكود، عشان نفس الـ build يتختبر فى الوضعين.
- **الفرونت إند:** build configuration جديدة `desktop` فى `angular.json` بتبدّل `environment.ts` بـ `environment.desktop.ts` (`edition: 'desktop'`). الشاشات بتسأل `EDITION.isDesktop` فى مكان واحد.
- **Electron:** موجود فى نسخة الديسكتوب بس، فى فولدر لوحده `src/Desktop` بـ `package.json` لوحده، فالـ `npm ci` بتاع الويب مبيتأثرش.
- **الداتا بيز:** PostgreSQL 17 محمول (نفس الإصدار اللى الـ CI بيختبر عليه)، والـ API هو اللى بيشغّله ويقفله، مش Electron.
- **العميل الواحد:** الكود يفضل multi-tenant زى ما هو. الديسكتوب فيه tenant واحد بس، والتسجيل بيتقفل بعد أول مرة.
- **الـ CI:** على كل PR يبنى ويختبر النسختين: تستات الباك إند فى الوضعين، build للويب و build للديسكتوب، e2e ويب كامل، e2e ديسكتوب مختصر، وبناء الـ installer + smoke test على Windows runner (مجانى لأن الريبو public).

## 1. الـ build flag بيشتغل إزاى

### الباك إند (runtime flag)

| الجزء | الويب | الديسكتوب |
|---|---|---|
| الإعداد | `Hosting:Mode=Web` (الافتراضى) | `Hosting:Mode=Desktop` + `ASPNETCORE_ENVIRONMENT=Desktop` |
| مين بيقدّم الواجهة | nginx / أى web server برا | الـ API نفسه: `UseStaticFiles` على فولدر `wwwroot` (build الـ Angular بس) + `MapFallbackToFile("index.html")`. الصور تفضل من `MediaController` بس زى ما هى |
| العنوان | زى ما هو | `http://127.0.0.1:<port>` بس، و `AllowedHosts=127.0.0.1;localhost` (حماية من DNS rebinding) |
| HTTPS redirect | شغال | مقفول (loopback) |
| CORS | `localhost:4200` | مفيش (نفس الـ origin) |
| الـ migrations | فى Development بس، مع بيانات demo | عند كل تشغيل، **من غير** بيانات demo |
| الأسرار (JWT key، باسورد Postgres) | user-secrets / env vars | تتولّد أول مرة وتتحفظ فى ملف محمى بـ Windows DPAPI (LocalMachine) |
| اللوجز | Console + ملف + Seq | ملف JSON فى `%ProgramData%\PMS\logs` بس، و Seq مقفول حتى لو حد حط له عنوان |
| الإيميل | SMTP | مفيش. "نسيت كلمة السر" مقفولة (السيرفر يرفض بكود)، والمدير بيدّى باسورد مؤقت زى دلوقتى |
| مدة التوكن | 120 دقيقة | 720 دقيقة (يوم شغل) |
| Postgres | سيرفر برا | `LocalPostgresManager` يشغّله ويقفله (ويتقفل فى الـ CI على Linux بـ `Desktop:ManagedPostgres=false`) |
| endpoints الديسكتوب (backup، license، logs export، setup status) | بترجع 404 | شغالة |

**الكود فين:**

- `PMS.SharedKernel/Common/Settings/EditionSettings.cs` (`Mode`)، و `DesktopSettings.cs` (DataRoot، Port، ManagedPostgres، PostgresBinPath، BackupRetention، ParentProcessId).
- `PMS.Application/Common/Interfaces/IEditionInfo.cs` (`IsDesktop`)، و interfaces: `IBackupService`، `ILicenseService`، `ILogExporter`، `ISetupState`.
- `PMS.Application/Features/DesktopSystem/` (use-case folders): `GetSetupStatus`، `CreateBackup`، `ListBackups`، `RestoreBackup`، `UpdateBackupSettings`، `ExportLogs`، `GetLicenseStatus`، `ActivateLicense`.
- `PMS.Infrastructure/Desktop/`: `LocalPostgresManager`، `DpapiSecretStore`، `BackupService` (`pg_dump` / `pg_restore` + media + تشفير)، `MachineFingerprint`، `LicenseVerifier`، `LogExporter`.
- `PMS.Api/Desktop/`: `DesktopEditionExtensions.AddDesktopEdition(builder)` و `UseDesktopEdition(app)`، `[DesktopOnly]` filter على `DesktopSystemController`، `ParentProcessWatchdog` (لو Electron مات، الـ API يقفل نفسه ويقفل Postgres)، `GET /health`.
- `Program.cs` بيتغير فى سطرين: `if (edition.IsDesktop) builder.AddDesktopEdition();` و `app.UseDesktopEdition()`. أى `if desktop` تانى فى الكود ممنوع إلا من خلال `IEditionInfo`، وفيه architecture test يتأكد إن مفيش حاجة برا `*.Desktop` بتستخدم أنواع الديسكتوب.

### الفرونت إند (build configuration)

| الجزء | الويب | الديسكتوب |
|---|---|---|
| `environment` | `edition: 'web'` | `environment.desktop.ts`: `edition: 'desktop'`، `apiBaseUrl: '/api'` |
| الأمر | `npm run build` | `npm run build:desktop` (`ng build --configuration desktop`) |
| الخطوط | **من جوه البرنامج للاتنين** (Inter + IBM Plex Sans Arabic، رخصة OFL) بدل Google Fonts | نفس الكلام |
| كشف الأوفلاين | النت + وصول الـ API | وصول الـ API بس، ومعاه probe على `/health` كل شوية وهو واقع |
| تسجيل محل جديد `/register` | زى ما هو | بيبقى `/setup` (أول مرة بس)، وبعدها مقفول |
| "نسيت كلمة السر" | موجودة | مستخبية |
| الطباعة | `window.print()` | `PrintService` بيكلم Electron ويطبع مباشرة على الطابعة المختارة، ولو مفيش طابعة مختارة يرجع لنافذة الطباعة |
| أقسام الإعدادات الزيادة | — | النسخ الاحتياطى، الترخيص، الطابعات، الدعم (تصدير اللوجز + رقم الإصدار) |

**الكود فين:** `core/edition/edition.ts` (`EDITION` token)، `core/desktop/desktop-bridge.service.ts` (غلاف `window.pmsDesktop` مع بديل للويب)، `core/print/print.service.ts`، تعديل `core/offline/connectivity.service.ts`، `features/setup/`، أقسام جديدة فى `features/management/settings/`، و `SCREEN_PERMISSIONS` للأقسام الجديدة.

### Electron (`src/Desktop/`)

- `main.ts`: قفل نسخة واحدة، شاشة تحميل، يختار port فاضى، يشغّل `PMS.Api.exe` بالـ env vars (مش command line)، يستنى `/health`، يفتح النافذة. عند القفل: يطلب من الـ API يقفل بهدوء (والـ API يقفل Postgres).
- الأمان: `contextIsolation`، `sandbox`، `nodeIntegration: false`، CSP، منع أى تنقل أو طلب لبرا `127.0.0.1` (`webRequest.onBeforeRequest` + `setWindowOpenHandler`)، DevTools مقفولة فى النسخة المتغلفة.
- `preload.ts` بيفتح للواجهة حاجات قليلة بس: `print(kind)`، `listPrinters()`، `chooseFolder()`، `appVersion`.

## 2. العميل الواحد (single tenant)

- كل الجداول تفضل بـ `TenantID` والـ query filters زى ما هى، فمفيش كود بيع اتغير.
- `RegisterTenantCommandHandler`: فى الديسكتوب لو فيه tenant موجود يرجع `SETUP.ALREADY_DONE` (400). الويب ميتأثرش.
- `GetSetupStatusQuery` (anonymous، ديسكتوب بس): بيرجع `setupRequired` وحالة الترخيص بس، من غير أى بيانات. **ده طلب anonymous جديد**، فلازم يتضاف للقائمة المسموحة فى `RequestAccessConventionTests` (قرار 2).
- المنطقة الزمنية الافتراضية وقت الـ setup = منطقة ويندوز متحولة لـ IANA (`TimeZoneInfo.TryConvertWindowsIdToIanaId`)، وبعدها الأيام بتتحسب من إعداد المحل زى الويب، مش من ساعة الجهاز.
- الـ slug بيتولّد تلقائى ومبيظهرش.

## 3. التغليف والتشغيل

| الحاجة | الطريقة |
|---|---|
| الـ API | `dotnet publish -r win-x64 --self-contained` (مفيش .NET runtime يتثبت) |
| الواجهة | `ng build --configuration desktop` جوه `wwwroot` بتاع الـ API المنشور |
| Postgres | zip الرسمى لويندوز (EDB binaries، رخصة PostgreSQL)، إصدار 17 مثبت برقمه و SHA256 فى سكربت `scripts/desktop/fetch-postgres.ps1`، ومتخفف (من غير pgAdmin و docs و stack builder) |
| فولدر البيانات | `%ProgramData%\PMS\` فيه `pgdata`، `media`، `logs`، `backups`، `config` (الأسرار المحمية + الترخيص) |
| أول تشغيل لـ Postgres | `initdb` بـ باسورد عشوائى و `scram-sha-256`، `listen_addresses=127.0.0.1`، `pg_hba` يسمح بـ 127.0.0.1 بس، port فاضى |
| الـ installer | electron-builder + NSIS (مجانى)، تثبيت للجهاز كله، shortcut، الـ uninstaller ميمسحش الداتا من غير ما يسأل |
| أول مرة يفتح | `/setup`: "محل جديد" (نفس فورم التسجيل) أو "استرجاع من نسخة احتياطية" (لو الجهاز اتغير)، وبعدين مفتاح الاسترجاع، وبعدين التفعيل |

## 4. الترخيص (منع نسخ البرنامج على أجهزة تانية)

- **بصمة الجهاز:** hash من `MachineGuid` بتاع ويندوز + UUID الماذربورد + serial الهارد بتاع الـ system. الترخيص يقبل لو 2 من 3 متطابقين، عشان تغيير هارد واحد ميوقفش المحل.
- **ملف الترخيص:** JSON فيه (رقم الجهاز، اسم العميل، تاريخ الإصدار، تاريخ الانتهاء لو فيه) وموقّع بـ ECDSA P-256 (موجود فى .NET نفسه، مجانى). البرنامج فيه الـ public key بس.
- **أداة الترخيص:** `tools/PMS.LicenseTool` (console app) بتشتغل على جهازك إنت بس. الـ private key **عمره ما يدخل الريبو** (يتحفظ عندك، وفيه architecture/gitleaks check إن مفيش private key فى الكود).
- **التفعيل أوفلاين:** الشاشة بتعرض رقم الجهاز → العميل يبعتهولك → تطلّع ملف ترخيص → يفتحه من الإعدادات.
- **من غير ترخيص:** فترة تجربة (قرار 3)، وبعدها الكتابة تتقفل بـ `LICENSE.REQUIRED`، بس التقارير والنسخ الاحتياطى والاسترجاع يفضلوا شغالين، عشان الداتا متتحبسش.
- **حدود صريحة:** ده بيمنع النسخ العادى (حد ينسخ الفولدر أو الـ installer لجهاز تانى). مبرمج شاطر يقدر يعدّل الـ binary؛ مفيش حل مجانى يمنع ده 100%.

## 5. النسخ الاحتياطى والاسترجاع

- **الملف:** `.pmsbak` = zip فيه `pg_dump -Fc` + فولدر الـ media + manifest (إصدار البرنامج، آخر migration، تاريخ، checksum)، ومشفّر بـ AES-256-GCM.
- **التلقائى:** نسخة يومية (أول تشغيل فى اليوم وعند القفل)، فى `backups` المحلى + نسخة للفولدر أو الفلاشة اللى المدير اختارها لو موجودة، والاحتفاظ بآخر 14. لو الفلاشة مش موجودة، تنبيه واضح فى الإعدادات والـ dashboard.
- **يدوى:** زرار "نسخة دلوقتى".
- **الاسترجاع:** من الإعدادات أو من شاشة الـ setup على جهاز جديد. قبل أى استرجاع نسخة تلقائية من الحالى. بيسترجع فى داتا بيز جديدة وبعدين يبدّلها، ولو النسخة أقدم يطبق الـ migrations، ولو أحدث من البرنامج يرفض بكود.
- **الصلاحيات:** `system.backup` (عمل نسخة)، `system.restore` (الاسترجاع)، Admin بس افتراضيا، ومعاهم migration بتديهم للـ tenants الموجودين و صفوف فى `RequestAccessMatrixTests`.
- **تصدير اللوجز:** `system.logs.export`، zip من فولدر logs (اللوج أصلا مفيهوش باسوردات ولا إيميلات ولا تليفونات). مفيش إرسال لسيرفر (قرارك 21 ديسمبر).
- ده منفصل عن تصدير بيانات الـ tenant فى الويب اللى قلت عليه "لا".

## 6. التشفير

| الحاجة | الحماية |
|---|---|
| النسخ الاحتياطية (أكتر حاجة بتطلع برا الجهاز على فلاشة) | AES-256-GCM بمفتاح الاسترجاع (قرار 4) |
| الأسرار (JWT key، باسورد Postgres) | DPAPI |
| الداتا بيز | بتسمع على 127.0.0.1 بس، باسورد عشوائى، و ACL على `pgdata` |
| الهارد كله | نصيحة للعميل يشغّل BitLocker (Windows Pro). مفيش تشفير داخلى للداتا بيز (قرار 5) |

ليه مش تشفير جوه الداتا بيز: Postgres المجانى مفيهوش TDE، وتشفير أعمدة زى التليفون هيبوّظ البحث، وأى حد أدمن على الجهاز يقدر يوصل للمفتاح على نفس الجهاز فى كل الأحوال.

## 7. التحديثات

- النسخة الجديدة = installer جديد (فلاشة أو تحميل). بيتثبت فوق القديم وميلمسش الداتا.
- أول تشغيل بعد التحديث: نسخة احتياطية تلقائية → migrations → لو حاجة فشلت يرجع للنسخة ويعرض رسالة. الـ installer بيرفض تنزيل إصدار أقدم.
- مفيش auto-update أونلاين (البرنامج ميكلمش النت). لو حبيته بعدين: `electron-updater` مجانى، بس محتاج مكان مش public للـ releases (قرار 6).
- من غير code signing (الشهادة مدفوعة) ويندوز هيحذّر أول مرة و "Run anyway" بيعدّيه (قرار 7).

## 8. الـ CI (كله مجانى)

| الـ job | بيعمل إيه | runner |
|---|---|---|
| `backend` (موجود) | + `DesktopModeTests` فى الـ integration tests بـ factory بـ `Hosting:Mode=Desktop` (setup مقفول بعد أول tenant، endpoints الديسكتوب 404 فى الويب، الـ SPA بيتقدّم، backup → مسح → استرجاع ببيانات عربى، الترخيص) | ubuntu |
| `frontend` (موجود) | + `npm run build:desktop` | ubuntu |
| `e2e` (موجود) | زى ما هو، الويب كامل | ubuntu |
| `e2e-desktop` (جديد) | الـ API فى وضع Desktop بيقدّم build الديسكتوب من نفس الـ origin، و specs ديسكتوب (setup، استرجاع، أوفلاين بـ `context.setOffline(true)` والكاشير يفضل يبيع أونلاين، النسخ الاحتياطى، الترخيص، تصدير اللوجز، مفيش "نسيت كلمة السر") + بيعة كاملة، بالعربى والإنجليزى | ubuntu |
| `desktop-package` (جديد) | تحميل Postgres بالـ SHA256، publish الـ API، build الواجهة، Electron + NSIS، تثبيت صامت، Playwright `_electron.launch`: setup → بيعة → نسخة احتياطية → قفل وفتح والداتا موجودة → uninstall. الـ installer يترفع artifact لمدة 7 أيام | windows-latest |

- الـ jobs الجديدة تتضاف للـ required checks فى الـ ruleset فى نفس اليوم (ده تعديل منك فى GitHub UI).
- Playwright browser يتثبت أول حاجة ويتشغل الـ e2e محليا قبل الـ push زى العادة، والـ Electron smoke بيتشغل على Windows فى الـ CI بس.

## 9. المراحل بالترتيب

كل مرحلة PR لوحدها، فيها تستاتها وتحديث الـ docs (CLAUDE.md، README الموديول، الـ vault، `PMS-Project-Status.xlsx`، `PMS_Unimplemented_Features.md`)، والـ merge بكلمة منك. لو مرحلة احتاجت تغيير عن الخطة، أوقف وأسألك.

| # | المرحلة | بتسلّم إيه | الاختبار |
|---|---|---|---|
| 1 | هيكل الـ flag | `Hosting:Mode` و `IEditionInfo` و `[DesktopOnly]`، build configuration `desktop`، الخطوط من جوه البرنامج للنسختين، الـ CI يبنى النسختين. الويب شغال زى ما هو | تستات الباك إند فى الوضعين، `build:desktop`، e2e الويب كله أخضر، architecture test |
| 2 | الـ API كبرنامج ديسكتوب | تقديم الواجهة، 127.0.0.1 + AllowedHosts، migrations عند التشغيل من غير demo، `/health`، توكن 12 ساعة، لوجز فى `%ProgramData%` و Seq مقفول، أسرار DPAPI، watchdog | `DesktopModeTests`، وأول نسخة من `e2e-desktop` (login + بيعة) |
| 3 | الـ setup والعميل الواحد | `/setup` (محل جديد)، قفل التسجيل، "نسيت كلمة السر" مقفولة، منطقة ويندوز الزمنية، مفتاح الاسترجاع (يعيد باسورد المالك)، مفاتيح الترجمة والأكواد | unit + integration + e2e ديسكتوب بالعربى والإنجليزى، `i18n:check` |
| 4 | الأوفلاين فى الديسكتوب | الأوفلاين = الـ API مش واصل بس، probe على `/health`، طابور البيع فى IndexedDB يفضل شبكة أمان | e2e: النت مقفول والبيع شغال أونلاين؛ الـ API واقف → بيع أوفلاين → يرجع → sync |
| 5 | Postgres المحمول | `LocalPostgresManager`، سكربت التحميل بالـ SHA256، initdb أول مرة، قفل وفتح سليم، تعافى بعد انقطاع الكهربا (stale `postmaster.pid`) | unit على Linux للإعدادات، integration على windows-latest بـ Postgres الحقيقى |
| 6 | غلاف Electron والطباعة | `src/Desktop`، النافذة والأمان، إعداد طابعة الإيصال وطابعة الليبلز، طباعة مباشرة للإيصال والمرتجع والليبلز | `desktop-package` smoke بـ `_electron.launch`؛ الطباعة على طابعة حقيقية يدوى (عندك) |
| 7 | النسخ الاحتياطى والاسترجاع وتصدير اللوجز | `.pmsbak` مشفّر، يومى + يدوى، فلاشة، 14 نسخة، استرجاع من الإعدادات ومن الـ setup، zip اللوجز، الصلاحيات الجديدة + migration | integration round-trip ببيانات عربى، e2e ديسكتوب، `RequestAccessMatrixTests` |
| 8 | الترخيص | بصمة الجهاز، التحقق من التوقيع، فترة التجربة، `LICENSE.REQUIRED` على الكتابة، شاشة التفعيل، `tools/PMS.LicenseTool` | unit (توقيع متلاعب فيه، جهاز تانى، منتهى، 2 من 3)، integration، e2e |
| 9 | الـ installer والتحديث | NSIS للجهاز كله، .NET self-contained، Postgres جوه، uninstall ميمسحش الداتا، تحديث فوق القديم بنسخة احتياطية قبله ورجوع لو فشل، منع الإصدار الأقدم | `desktop-package`: تثبيت صامت، تحديث من إصدار قبله، uninstall |
| 10 | تجربة على جهاز حقيقى | Windows نضيف من غير نت، antivirus، قطع كهربا، طابعة حرارية، فصل الفلاشة، جهاز بطىء | checklist يدوى عندك + دليل المستخدم فصل الديسكتوب (برا الريبو زى باقى الدليل) |

المراحل 1 لـ 4 بتدّيك برنامج شغال من المتصفح على جهاز فيه Postgres عادى، قبل أى غلاف. ده بيخلينا نختبر بدرى.

## 10. القرارات (اتوافق عليها كلها باقتراحاتى، 22 ديسمبر)

1. **الخطوط من جوه البرنامج للويب كمان؟** اقتراحى: أيوه، أبسط من flag وبيشيل الاعتماد على Google.
2. **طلب anonymous جديد لحالة الـ setup (ديسكتوب بس، مفيهوش بيانات)؟** اقتراحى: أيوه، ومعاه تعديل قائمة الطلبات المسموحة فى `CLAUDE.md` والتستات.
3. **الترخيص:** اقتراحى: تجربة 14 يوم، والترخيص دائم للجهاز (من غير انتهاء)، ولو الجهاز اتغير تطلّع ترخيص جديد. بعد التجربة البيع يتقفل والتقارير والنسخ الاحتياطى يفضلوا.
4. **مفتاح استرجاع واحد وقت الـ setup** يتطبع/يتحفظ: بيفك تشفير النسخ الاحتياطية على جهاز جديد، وبيعيد باسورد المالك لو نسيه. اقتراحى: أيوه (البديل باسورد للنسخ لوحده، ولو اتنسى النسخ متتفتحش).
5. **مفيش تشفير جوه الداتا بيز**، والاعتماد على 127.0.0.1 + ACL + نصيحة BitLocker + تشفير النسخ. اقتراحى: أيوه.
6. **التحديث:** installer أوفلاين بس دلوقتى. اقتراحى: أيوه، والـ installer الحقيقى تبنيه وتوزعه إنت، مش من GitHub Releases العام.
7. **Code signing:** اقتراحى: من غيره دلوقتى (مدفوع)، والعميل يضغط "Run anyway" أول مرة.
8. **طابعتين منفصلتين (إيصال وليبلز) وطباعة مباشرة:** اقتراحى: أيوه، ولو مفيش طابعة مختارة نافذة الطباعة العادية.
9. **الـ CI:** `e2e-desktop` و `desktop-package` على كل PR وكـ required checks. اقتراحى: أيوه، رغم إنهم هيزودوا وقت الـ CI حوالى ربع ساعة.
10. **مين بيشغّل Postgres:** الـ API مش Electron، عشان يتختبر بتستات .NET. اقتراحى: الـ API.

## 11. المخاطر

- Postgres المحمول على أجهزة المحلات (صلاحيات، antivirus بيوقف `postgres.exe`، port مشغول). بيتعرف بس فى مرحلة 10 على جهاز حقيقى.
- حجم الـ installer (Electron + .NET + Postgres) تقريبا 250 لـ 350 ميجا.
- الطباعة المباشرة على الطابعة الحرارية بتاعتك (المقاس والهوامش) محتاجة تجربة يدوية.
- الـ CI artifact بتاع الـ installer هيبقى متاح لأى حد عنده حساب GitHub لأن الريبو public؛ الترخيص هو اللى بيحمى، ومدة الاحتفاظ 7 أيام.
- الترخيص بيمنع النسخ العادى بس، مش الهاكر.
- بعد كل PR فى الويب، لازم `e2e-desktop` يفضل أخضر؛ ده التمن الطبيعى لنفس الكود، وهو اللى بيمنع النسختين يبعدوا عن بعض.

## 12. التعارض مع الشغل الشغال دلوقتى

فيه PRين فى thread تانى (الإيميل الفريد، وتصليحات مراجعة الدوكيومنتيشن الخمسة). المرحلة 1 بتلمس `Program.cs` و `angular.json` و `environment` و الـ CI، ومش بتلمس شاشات الفروع والتحويلات والمنتجات وإعدادات الـ POS. هبدأ المرحلة 1 من `master` بعد ما الاتنين يتعملهم merge، أو أعمل rebase عليهم لو اتأخروا.

## 13. قرارات اتاخدت أثناء التنفيذ (22 ديسمبر، PR #75)

القرارات دى أنا اللى اخترتها، لأن صاحب المشروع قال ناخد اقتراحى فى أى قرار يطلع:

1. **أيقونة البرنامج:** عملت أيقونة مؤقتة بسيطة (`src/Desktop/build/icon.ico`). تتغير بعدين لو فيه لوجو.
2. **نسخة PostgreSQL للويندوز:** `17.7-1` من حزم EDB. التحميل كان مقفول من البيئة السحابية، فالـ SHA-256 اتثبت فى `scripts/desktop/postgres-windows.json` من أول تشغيل للـ CI على Windows، والـ CI دلوقتى بيرفض أى ملف مختلف.
3. **ميعاد النسخة اليومية:** أول مرة البرنامج يتشيك فى اليوم (كل ساعة)، حسب يوم المحل فى المنطقة الزمنية الرئيسية، مش وقت قفل المحل.
4. **مفتاح الترخيص:** اتعمل زوج مفاتيح جديد. العام جوه البرنامج، والخاص فى فولدر المشروع (`desktop-license/`) وبرا الريبو. لازم يتنقل لمكان أوفلاين.
5. **الطلبات المفتوحة من غير تسجيل دخول:** 3 بس، وكلهم ديسكتوب: حالة الـ setup، الاسترجاع وقت الـ setup (قبل ما يبقى فيه محل بس)، وإعادة الباسورد بمفتاح الاسترجاع. الاتنين الأخرانيين عليهم rate limit.
6. **صلاحية جديدة `system.manage`** للـ Admin بس (النسخ الاحتياطى والترخيص ومفتاح الاسترجاع وتصدير اللوجز)، ومعاها migration تديها للـ Admin الموجودين.
7. **الطابعات** متسجلة على الجهاز نفسه (localStorage)، مش فى الداتا بيز، لأنها خاصة بالجهاز.
8. **ترتيب النصوص فى الداتا بيز:** `initdb` بـ ICU locale `und`، عشان العربى والإنجليزى يترتبوا صح على أى ويندوز.
9. **ثغرات أدوات الـ build:** `tar` و `semver` اتثبتوا على نسخ مصلّحة فى `src/Desktop/package.json` (overrides). اللى فاضل `minimatch` (متوسطة) و `plist` (لتوقيع الماك بس)، وكلهم أدوات build مش جوه البرنامج.
10. **الـ CI:** e2e الديسكتوب بيشتغل على Linux (الـ API فى وضع الديسكتوب بـ Postgres الـ CI)، والـ installer والـ smoke test على Windows runner.
