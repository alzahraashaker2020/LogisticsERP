# Backend: Data / Application / API

افتح `LogisticsERP.sln` في مجلد المشروع الأصلي. المشروع الجديد `LogisticsERP.Data` يحل محل `LogisticsERP.Infrastructure` في الـSolution. طبقة `Application` تبقى Class Library، وتستقبل الـAPI منها الخدمات فقط.

## الاعتماد بين المشاريع

```text
API ───────────► Application ───────────► Domain
 │                     ▲
 └── Data (DI only) ────┘
```

- `Data`: Entity Framework Core 10.0.12 مع SQL Server، و`LogisticsErpDbContext`، و94 كيانًا مع إعدادات الجداول والمفاتيح والأنواع والقيم الافتراضية وRowVersion. تنفيذ الـRepositories والوصول للبيانات داخل هذه المكتبة فقط.
- `Application`: واجهات الـRepositories، خدمات الأعمال لكل الوحدات، قواعد التحقق من طلبات الشحن والفرز والأطراف والماليات، وسياسات تسجيل الدخول وكلمات المرور والجلسات. لا تعتمد على Data أو EF أو SqlClient أو API.
- `API`: HTTP وJWT authorization، ربط الطلبات، استدعاء خدمات Application، وتنسيق الردود. إعداد Data في Program هو نقطة تركيب الاعتماد فقط. لا SQL ولا اتصالات قاعدة بيانات ولا حقن Repositories في Endpoints.

الدوال العامة تحمل أسماء واضحة وAsync مثل `GetAllCompaniesAsync`, `GetAllBranchesAsync`, `GetAllShipmentsAsync`, `GetAllCashHandoversAsync` و`CreateCashHandoverAsync`. قراءة الشركات تبقى محصورة في الشركة الحالية، ولا تضيف وصولًا لشركات أخرى.

## Entity Framework وقاعدة البيانات الموجودة

استخدمنا Database-first mapping مطابقًا للوصف الحالي، دون `EnsureCreated` أو `Migrate` أو إعادة إنشاء جداول. قراءات البيانات الأساسية، وقراءات وتحديثات المستخدمين والصلاحيات وتسجيل الدخول والجلسات، تستخدم LINQ وSaveChanges وExecuteUpdate من EF Core.

المعاملات التشغيلية والمالية الحالية التي تنفذ Stored Procedures، وبعض استعلامات البيانات الخاصة بها، ما زالت داخل Data. اتصالاتها يملكها DbContext، وتبقى معاملات الحجز والعهدة والإسناد والتسويات والرد المالي ومنع التكرار في مكانها. هذه ليست إعادة كتابة لكل Stored Procedure إلى LINQ؛ ولا يوجد SQL داخل Application أو API. EF Core يدعم استخدام SQL وStored Procedures خلف طبقة البيانات: [Microsoft documentation](https://learn.microsoft.com/en-us/ef/core/querying/sql-queries).

الاستعلامات تطبق companyId، وسياق الفرع يعاد ضبطه لكل اتصال قبل الاستعلام حتى لا يتسرب نطاق مستخدم عبر Connection Pool. تحديث كلمات المرور والصلاحيات وإلغاء الجلسات يبقى ذريًا، وتدوير Refresh Token يحافظ على القفل والمعاملة وإبطال العائلة عند إعادة الاستخدام.

## الرد الموحد

ردود JSON تحت `/api/v1` تستخدم:

```json
{
  "viewModel": { "items": [], "totalCount": 0, "page": 1, "pageSize": 25 },
  "statusCode": 200,
  "statusMessage": "OK"
}
```

`statusCode` يطابق كود HTTP، ومحتوى المشكلة في `viewModel` عند الخطأ. ETag وLocation وNo-store لا تتغير بسبب التغليف. HTTP 204/304 وHEAD لا تحمل جسمًا، ويظهر الوصف في `X-Status-Message`. ملفات Excel وHealth endpoints تبقى في صيغة النقل الخاصة بها. Swagger يصف الشكل الجديد.

Angular يفك ViewModel في مكان واحد ويحافظ على أكواد HTTP وETag. مسارا Login وRefresh اللذان يتجاوزان Interceptors يفكان ViewModel أيضًا. اختبارات API تتحقق من StatusCode وStatusMessage قبل فحص ViewModel؛ لذلك لم تُخفَ تغييرات عقد النقل عن الاختبارات.

## التحقق

- 382 اختبار Backend كامل، بدون فشل أو تخطي، تشمل عزل الشركة والفرع، الجلسات، العمليات والماليات، وعزل اعتماد Application عن قاعدة البيانات ومنع أوامر SQL وحقن Repositories في الـAPI.
- 80 اختبار Angular تشمل الرد الموحد، تسجيل الدخول وRefresh، تعارض النسخ والطلبات المالية غير المؤكدة.
- دورة متصفح فعلية على `LogisticsERP_UpgradeValidation` من إنشاء واستلام وفرز الشحنات، للإسناد والتوصيل والتحصيل والعهدة والمرتجعات والتسويات والمدفوعات والعكس.

نتائج التحقق في `docs/validation/layering-*`. النسخة السابقة من مصادر المشروع محفوظة في `backups/before-layering`، ولا توجد تغييرات DDL أو حذف سجلات ضمن إعادة التقسيم.

الفحص على النسخة المحلية نجح أيضًا: بناء المشروع الأصلي و23 اختبارًا لا تحتاج كتابة بيانات، و18 اختبار Swagger/معمارية، و4 اختبارات متصفح للدخول والصلاحيات والهاتف. المقارنة بالمفاتيح أثبتت وجود 152 سجلًا أصليًا في 78 جدولًا، دون سجل مفقود. المقارنة الكاملة بأقدم Snapshot أظهرت انتقال التسويتين 1 و2 من APPROVED إلى PAID؛ سجل الدفع رقم 3 بقيمة 2 جنيه يؤكد التنفيذ بحساب المستخدم 2 بتاريخ 2026-10-12 18:07:22 UTC. الحالة المدفوعة محفوظة ولم تُعكس ضمن إعادة التقسيم.

