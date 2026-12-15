# تعليقات الكود بالعربي: وين تحط كل تعليق

## طريقة الاستخدام
- كل تعليق تحت معه **اسم الملف** و**السطر اللي تحط التعليق فوقه بالضبط**. رقم السطر تقريبي، فاعتمد على نص السطر.
- في VS Code: افتح الملف، اضغط `Ctrl+F` والصق نص السطر، وبعدها حط المؤشر في **أول السطر** واضغط Enter وحط التعليق في السطر الفاضي اللي فوقه.
- خلّ التعليق بنفس **مسافة البداية** (indentation) حقت السطر اللي تحته، عشان يطلع مرتب.
- لا تحط التعليق في **نص** سطر كود، ولا داخل نص بين علامات تنصيص `"..."`. لازم يكون في سطر لحاله.
- `//` تشتغل في ملفات C# (`.cs`) وملفات JavaScript (`.js`)، فما تحتاج أي تغيير.
- بعد ما تخلص، شغّل النظام مرة وتأكد إنه يفتح. التعليقات ما تغيّر شي في الشغل.

> **نصيحة للمناقشة:** الأقسام مرتبة على شكل **رحلات** (Flows). لو سألك الدكتور "وريني الكود حق الحجز"، افتح الملفات بنفس ترتيب القسم 2 وامش مع التعليقات من 1 لين آخر واحد.

---

## 0) تشغيل النظام: `Program.cs`

### 0.1 `src/Dgp.Api/Program.cs`: سطر 13 تقريباً
فوق السطر:
```csharp
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
```
التعليق:
```csharp
// هذا أول ملف يشتغل لما نشغّل السيرفر، كأنه "المفتاح الرئيسي" للنظام
// هنا نثبّت التاريخ على الميلادي عشان أرقام التذاكر ما تطلع بالهجري (هذا كان البق D-01)
```

### 0.2 `src/Dgp.Api/Program.cs`: سطر 31 تقريباً
فوق السطر:
```csharp
var provider = config["Database:Provider"] ?? "PostgreSQL";
```
التعليق:
```csharp
// هنا نربط النظام بقاعدة البيانات PostgreSQL عن طريق Entity Framework Core
```

### 0.3 `src/Dgp.Api/Program.cs`: سطر 42 تقريباً
فوق السطر:
```csharp
builder.Services.AddSingleton(TimeProvider.System);
```
التعليق:
```csharp
// هنا نسجّل كل الخدمات (Services). كل خدمة مسؤولة عن جزء: التذاكر، الحجوزات، الـ QR، الشات بوت...
// الـ Controller ما يسوي منطق، بس يستقبل الطلب ويرسله للخدمة المناسبة
```

### 0.4 `src/Dgp.Api/Program.cs`: سطر 64 تقريباً
فوق السطر:
```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
```
التعليق:
```csharp
// هنا إعداد تسجيل الدخول بالـ JWT: كل طلب لازم يجي معه توكن موقّع، والسيرفر يتأكد من التوقيع والصلاحية
```

### 0.5 `src/Dgp.Api/Program.cs`: سطر 82 تقريباً
فوق السطر:
```csharp
var loginPerMinute = config.GetValue("RateLimits:LoginPerMinute", 10);
```
التعليق:
```csharp
// هنا نحدد عدد المحاولات: 10 محاولات دخول بالدقيقة، عشان نمنع أحد يجرب باسوردات كثير (Brute force)
```

### 0.6 `src/Dgp.Api/Program.cs`: سطر 122 تقريباً
فوق السطر:
```csharp
app.Use(async (http, next) =>
```
التعليق:
```csharp
// هنا نضيف Security Headers لكل رد من السيرفر: تمنع تضمين الموقع في موقع ثاني، وتمنع سكربتات من برا (CSP)
```

---

## 1) تسجيل الدخول

### 1.1 `src/Dgp.Api/wwwroot/js/views/login.js`: سطر 22 تقريباً
فوق السطر:
```js
      const result = await api.post('/api/auth/login', { username: fd.get('username'), password: fd.get('password') });
```
التعليق:
```js
      // هنا أول شي يشتغل بعد ما المستخدم يضغط Sign in: نرسل اسم المستخدم والباسورد للسيرفر
```

### 1.2 `src/Dgp.Api/Services/AuthService.cs`: سطر 38 تقريباً
فوق السطر:
```csharp
    public async Task<LoginResult> LoginAsync(string username, string password)
```
التعليق:
```csharp
    // هنا يوصل طلب الدخول في السيرفر: ندور على المستخدم ونتأكد من الباسورد
```

### 1.3 `src/Dgp.Api/Services/AuthService.cs`: سطر 43 تقريباً
فوق السطر:
```csharp
        var verified = user is { IsActive: true } &&
```
التعليق:
```csharp
        // الباسورد ما يتخزن كنص عادي، يتخزن Hash. هنا نقارن الـ Hash، وإذا الحساب موقوف ما يدخل
```

### 1.4 `src/Dgp.Api/Services/AuthService.cs`: سطر 56 تقريباً
فوق السطر:
```csharp
        var expires = DateTime.UtcNow.AddHours(jwt.Value.ExpiryHours);
```
التعليق:
```csharp
        // إذا الدخول صح، نسوي توكن JWT فيه رقم المستخدم ودوره (طالب / دكتور / فني) ووقت انتهاء
```

### 1.5 `src/Dgp.Api/wwwroot/js/api.js`: سطر 45 تقريباً
فوق السطر:
```js
  if (auth.token) headers.Authorization = `Bearer ${auth.token}`;
```
التعليق:
```js
  // كل طلب يطلع من الواجهة للسيرفر، نلصق معه التوكن عشان السيرفر يعرف مين المستخدم
```

### 1.6 `src/Dgp.Api/wwwroot/js/app.js`: سطر 41 تقريباً
فوق السطر:
```js
function match(path) {
```
التعليق:
```js
// هذا الراوتر: يشوف الرابط بعد # ويقرر أي صفحة يعرض، ويتأكد إن دور المستخدم مسموح له يشوفها
```

---

## 2) حجز معمل (من الضغط على الزر لين الموافقة)

### 2.1 `src/Dgp.Api/wwwroot/js/views/bookings.js`: سطر 35 تقريباً
فوق السطر:
```js
export async function bookingNewView(root, params, query) {
```
التعليق:
```js
// هذي صفحة فورم الحجز. تفتح لما الدكتور يضغط Request booking
```

### 2.2 `src/Dgp.Api/wwwroot/js/views/bookings.js`: سطر 54 تقريباً
فوق السطر:
```js
  async function refreshAvailability() {
```
التعليق:
```js
  // أول ما يختار المعمل والتاريخ، نجيب الحجوزات الموجودة ذاك اليوم ونعرضها، عشان يشوف الأوقات المحجوزة قبل لا يرسل
```

### 2.3 `src/Dgp.Api/wwwroot/js/views/bookings.js`: سطر 85 تقريباً
فوق السطر:
```js
    const startAt = new Date(`${dateIn.value}T${fromIn.value}`);
```
التعليق:
```js
    // هنا يشتغل أول شي بعد الضغط على Submit request: نجمع التاريخ والوقت ونتأكد إن وقت النهاية بعد البداية
```

### 2.4 `src/Dgp.Api/wwwroot/js/views/bookings.js`: سطر 92 تقريباً
فوق السطر:
```js
    const saved = existing ? await api.put(`/api/bookings/${existing.id}`, body) : await api.post('/api/bookings', body);
```
التعليق:
```js
    // هنا نرسل الطلب للسيرفر: POST إذا حجز جديد، و PUT إذا تعديل حجز موجود
```

### 2.5 `src/Dgp.Api/Controllers/OperationsControllers.cs`: سطر 27 تقريباً
فوق السطر:
```csharp
    [HttpPost]
    [Authorize(Roles = Roles.Academic)]
    public async Task<ActionResult<BookingDto>> Create(BookingRequest req)
```
(حطه فوق `[HttpPost]` اللي قبل `Create(BookingRequest req)` بالضبط)

التعليق:
```csharp
    // هنا يوصل طلب الحجز في السيرفر. [Authorize] يعني بس الدكاترة (Academic Staff) يقدرون يحجزون
```

### 2.6 `src/Dgp.Api/Services/BookingService.cs`: سطر 63 تقريباً
فوق السطر:
```csharp
    public async Task<BookingDto> CreateAsync(Actor actor, BookingRequest req)
```
التعليق:
```csharp
    // هنا منطق الحجز كامل: نتحقق، بعدين نحفظ، بعدين نسجل في الـ Audit ونرسل تنبيه للفنيين
```

### 2.7 `src/Dgp.Api/Services/BookingService.cs`: سطر 68 تقريباً (أول مرة يطلع السطر، داخل CreateAsync)
فوق السطر:
```csharp
        var (start, end) = ValidateWindow(req);
```
التعليق:
```csharp
        // تحقق 1: الوقت منطقي (مو بالماضي، النهاية بعد البداية، وما يزيد عن 12 ساعة)
        // تحقق 2: المعمل موجود ومتاح للحجز، وعدد الحضور ما يزيد عن سعته
```

### 2.8 `src/Dgp.Api/Services/BookingService.cs`: سطر 73 تقريباً
فوق السطر:
```csharp
        await EnsureNoConflictAsync(actor.Id, facility.Id, start, end, excludeId: null);
```
التعليق:
```csharp
        // تحقق 3 وأهم واحد: ما فيه حجز ثاني معتمد في نفس المعمل ونفس الوقت (منع التعارض)
```

### 2.9 `src/Dgp.Api/Services/BookingService.cs`: سطر 83 تقريباً
فوق السطر:
```csharp
        booking.Number = $"BKG-{booking.CreatedAt:yyyy}-{booking.Id:D5}";
```
التعليق:
```csharp
        // بعد الحفظ نعطي الحجز رقم مرتب زي BKG-2026-00012، ونضيفه لسجل تاريخ الحجز
```

### 2.10 `src/Dgp.Api/Services/BookingService.cs`: سطر 87 تقريباً
فوق السطر:
```csharp
        var staff = await db.Users.Where(u => u.Role == UserRole.TechnicalStaff && u.IsActive).Select(u => u.Id).ToListAsync();
```
التعليق:
```csharp
        // نرسل تنبيه لكل الفنيين إن فيه طلب حجز جديد ينتظر قرارهم
```

### 2.11 `src/Dgp.Api/Services/BookingService.cs`: سطر 233 تقريباً
فوق السطر:
```csharp
    public async Task EnsureNoConflictAsync(int actorId, int facilityId, DateTime start, DateTime end, int? excludeId)
```
التعليق:
```csharp
    // دالة كشف التعارض: تدور على أي حجز "معتمد" في نفس المعمل يتداخل وقته مع الوقت المطلوب
```

### 2.12 `src/Dgp.Api/Services/BookingService.cs`: سطر 237 تقريباً
فوق السطر:
```csharp
            .Where(b => b.StartAt < end && start < b.EndAt)
```
التعليق:
```csharp
            // معادلة التداخل: الحجزين يتعارضون إذا كل واحد يبدأ قبل ما ينتهي الثاني
            // يعني 8-10 و 10-12 ما يتعارضون، لكن 8-10 و 9-11 يتعارضون
```

### 2.13 `src/Dgp.Api/Services/BookingService.cs`: سطر 243 تقريباً
فوق السطر:
```csharp
        audit.Record(actorId, "booking.conflict", "LabFacility", facilityId, new { start, end, clash = clash.Number });
```
التعليق:
```csharp
        // حتى المحاولة المرفوضة نسجلها، عشان الإدارة تشوف في التقارير وش المعامل اللي عليها ضغط
```

### 2.14 `src/Dgp.Api/Services/BookingService.cs`: سطر 150 تقريباً
فوق السطر:
```csharp
    public async Task<BookingDto> DecideAsync(Actor actor, int id, BookingDecisionRequest req)
```
التعليق:
```csharp
    // هنا يشتغل لما الفني يضغط Approve أو Reject. والسبب إجباري ويتسجل
```

### 2.15 `src/Dgp.Api/Services/BookingService.cs`: سطر 161 تقريباً
فوق السطر:
```csharp
            if (b.Facility.Readiness == ReadinessStatus.NotReady && !req.OverrideReadiness)
```
التعليق:
```csharp
            // ربط الحجز بجاهزية المعمل: إذا المعمل Not Ready ما تنقبل الموافقة إلا بتجاوز صريح يتسجل في الـ Audit
```

### 2.16 `src/Dgp.Api/Services/BookingService.cs`: سطر 175 تقريباً
فوق السطر:
```csharp
        if (approve && b.SpecialRequirements is not null && b.PreparationTicketId is null)
```
التعليق:
```csharp
        // إذا الدكتور طلب متطلبات خاصة (برنامج، جهاز إضافي)، النظام يفتح تذكرة تجهيز للفنيين تلقائياً
```

---

## 3) مسح الـ QR

### 3.1 `src/Dgp.Api/wwwroot/js/views/scan.js`: سطر 41 تقريباً
فوق السطر:
```js
    await scanner.start({ facingMode: 'environment' }, { fps: 10, qrbox: { width: 240, height: 240 } }, (text) => {
```
التعليق:
```js
    // هنا نشغل الكاميرا الخلفية في الجوال ونبدأ نقرأ الـ QR
```

### 3.2 `src/Dgp.Api/wwwroot/js/views/scan.js`: سطر 45 تقريباً
فوق السطر:
```js
      scanner.stop().catch(() => {}).finally(() => { location.hash = `#/qr/${encodeURIComponent(extractCode(text))}`; });
```
التعليق:
```js
      // أول ما يقرأ الكود: نطفي الكاميرا ونروح لصفحة الجهاز اللي يخصه هذا الكود
```

### 3.3 `src/Dgp.Api/Services/QrService.cs`: سطر 46 تقريباً
فوق السطر:
```csharp
    public static string NormalizeCode(string raw)
```
التعليق:
```csharp
    // سواء الكود جا كرابط كامل أو كلمة بس (a-prj-101)، هنا ناخذ الكود من آخر الرابط
    // عشان كذا الملصق يشتغل حتى لو تغيّر رابط الموقع
```

### 3.4 `src/Dgp.Api/Services/QrService.cs`: سطر 61 تقريباً
فوق السطر:
```csharp
        if (logScan)
```
التعليق:
```csharp
        // كل مسح يتسجل: مين مسح، أي جهاز، ومتى. هذا يفيد في التقارير والمراجعة
```

---

## 4) المساعد الذكي (الشات بوت)

### 4.1 `src/Dgp.Api/wwwroot/js/views/chat.js`: سطر 19 تقريباً
فوق السطر:
```js
    session = await api.post('/api/chatbot/sessions', { qrCode: query.qr });
```
التعليق:
```js
    // إذا المستخدم جا من مسح QR، نفتح محادثة ونرسل معها كود الجهاز، عشان البوت يعرف الجهاز والمعمل من البداية
```

### 4.2 `src/Dgp.Api/Services/ChatbotService.cs`: سطر 189 تقريباً
فوق السطر:
```csharp
        var best = (await kb.SearchAsync(symptoms, session.Category ?? assetCategory, tried, take: 1)).FirstOrDefault()?.Article;
```
التعليق:
```csharp
        // هنا البوت يدور في قاعدة المعرفة (Knowledge Base) على أنسب حل للمشكلة، ويتجاهل الحلول اللي جربها المستخدم قبل
```

### 4.3 `src/Dgp.Api/Services/ChatbotService.cs`: سطر 196 تقريباً
فوق السطر:
```csharp
        var reply = await llm.ReplyAsync(conversation, grounding, await DescribeLocationAsync(session));
```
التعليق:
```csharp
        // الذكاء الاصطناعي يصيغ الرد، لكن لازم يعتمد على المقالة اللي لقيناها (Grounding) عشان ما يألّف حلول من عنده
```

### 4.4 `src/Dgp.Api/Services/ChatbotService.cs`: سطر 197 تقريباً
فوق السطر:
```csharp
        reply ??= TemplateReply(grounding, tried.Count > 0);
```
التعليق:
```csharp
        // إذا الذكاء الاصطناعي مو متوفر (ما فيه نت أو ما فيه API key)، نرد برد جاهز من نفس المقالة، فالبوت ما يوقف
```

### 4.5 `src/Dgp.Api/Services/ChatbotService.cs`: سطر 90 تقريباً
فوق السطر:
```csharp
        if (req.Solved == true)
```
التعليق:
```csharp
        // إذا المستخدم ضغط "Yes, it's fixed": المشكلة انحلت بدون تذكرة، ونزيد عداد فائدة المقالة
        // وإذا ضغط "No, still broken" نروح للـ else ونقترح الحل اللي بعده
```

### 4.6 `src/Dgp.Api/Services/ChatbotService.cs`: سطر 113 تقريباً
فوق السطر:
```csharp
    public async Task<TicketDraftDto> EscalateAsync(Actor actor, Guid id)
```
التعليق:
```csharp
    // هنا يشتغل لما المستخدم يضغط Create ticket من الشات
    // البوت يجهز مسودة تذكرة فيها وصف المشكلة والجهاز والحلول اللي ما نفعت، عشان الفني ما يعيد نفس الأسئلة
```

---

## 5) التذكرة (من الإرسال لين الإغلاق)

### 5.1 `src/Dgp.Api/wwwroot/js/views/tickets.js`: سطر 173 تقريباً
فوق السطر:
```js
      ticket = await api.post('/api/tickets', body);
```
التعليق:
```js
      // هنا يشتغل بعد ما المستخدم يضغط Submit في فورم التذكرة: نرسل التذكرة للسيرفر
```

### 5.2 `src/Dgp.Api/Services/TicketService.cs`: سطر 18 تقريباً
فوق السطر:
```csharp
    public static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> StaffTransitions =
```
التعليق:
```csharp
    // هذي "خريطة الحالات" (State machine): من كل حالة، وش الحالات المسموح ننتقل لها
    // مثلاً ما تقدر تقفل تذكرة New على طول، لازم تمر بالحل أول
```

### 5.3 `src/Dgp.Api/Services/TicketService.cs`: سطر 32 تقريباً
فوق السطر:
```csharp
    public async Task<TicketDetailDto> CreateAsync(Actor actor, CreateTicketRequest req)
```
التعليق:
```csharp
    // هنا تنشأ التذكرة في السيرفر. الفني ما يقدر يفتح تذكرة، بس الطالب والدكتور
```

### 5.4 `src/Dgp.Api/Services/TicketService.cs`: سطر 50 تقريباً (أول مرة يطلع السطر، داخل CreateAsync)
فوق السطر:
```csharp
        sla.ApplyDueDates(ticket);
```
التعليق:
```csharp
        // نربط التذكرة بالجهاز/المعمل وبمحادثة الشات، وبعدها نحسب مواعيد الـ SLA (متى لازم الرد ومتى لازم الحل) حسب الأولوية
```

### 5.5 `src/Dgp.Api/Services/TicketService.cs`: سطر 216 تقريباً
فوق السطر:
```csharp
    public async Task<TicketDetailDto> AssignAsync(Actor actor, int id, AssignTicketRequest req)
```
التعليق:
```csharp
    // هنا يشتغل لما الفني يضغط Assign: نحدد مين المسؤول عن التذكرة، ونبلّغه ونبلّغ صاحب التذكرة
```

### 5.6 `src/Dgp.Api/Services/TicketService.cs`: سطر 254 تقريباً
فوق السطر:
```csharp
        if (!StaffTransitions[from].Contains(to))
```
التعليق:
```csharp
        // هنا يشتغل لما الفني يضغط Start work أو Resolve: أول شي نتأكد إن الانتقال مسموح في خريطة الحالات
```

### 5.7 `src/Dgp.Api/Services/TicketService.cs`: سطر 259 تقريباً
فوق السطر:
```csharp
            // Governance rule from the GP1 findings: no resolution without a documented summary.
```
التعليق:
```csharp
            // قاعدة حوكمة من نتائج GP1: ما تنحل تذكرة بدون ملخص للحل (10 أحرف على الأقل)، عشان يتوثق وش انسوى
```

### 5.8 `src/Dgp.Api/Services/TicketService.cs`: سطر 287 تقريباً
فوق السطر:
```csharp
        if (to == TicketStatus.Resolved && t.Asset is not null)
```
التعليق:
```csharp
        // إذا التذكرة على جهاز معين، الحل يتسجل تلقائياً في سجل صيانة الجهاز
```

### 5.9 `src/Dgp.Api/Services/TicketService.cs`: سطر 387 تقريباً
فوق السطر:
```csharp
    public async Task<TicketDetailDto> ConfirmClosureAsync(Actor actor, int id)
```
التعليق:
```csharp
    // التذكرة ما تنقفل نهائياً إلا لما صاحبها يأكد إن المشكلة انحلت، أو يقدر يرجّعها (Reopen) إذا ما انحلت
```

---

## 6) الـ SLA (مواعيد الرد والحل)

### 6.1 `src/Dgp.Api/Services/SlaPolicy.cs`: سطر 15 تقريباً
فوق السطر:
```csharp
    public Dictionary<TicketPriority, SlaTarget> Targets { get; set; } = new()
```
التعليق:
```csharp
    // جدول الـ SLA: لكل أولوية وقت للرد ووقت للحل. مثلاً Critical: رد خلال 30 دقيقة وحل خلال 4 ساعات
```

### 6.2 `src/Dgp.Api/Services/SlaPolicy.cs`: سطر 40 تقريباً
فوق السطر:
```csharp
    public SlaState Evaluate(Ticket t, DateTime now)
```
التعليق:
```csharp
    // هنا نحسب حالة التذكرة: On track (تمام)، At risk (راح 75% من الوقت)، Breached (تأخرت)، Met (انحلت في وقتها)
```

---

## 7) سجل المراجعة (Audit)

### 7.1 `src/Dgp.Api/Services/AuditService.cs`: سطر 14 تقريباً
فوق السطر:
```csharp
    public void Record(int? actorId, string action, string entityType, object? entityId, object? details = null)
```
التعليق:
```csharp
    // أي عملية مهمة في النظام تنادي هذي الدالة: مين سواها، وش سوى، على أي شي، ومتى
    // هذا اللي يخلي النظام "محوكم": كل قرار له أثر يقدر أي أحد يراجعه
```

---

## 8) نسخة الجوال (PWA)

### 8.1 `src/Dgp.Api/wwwroot/sw.js`: سطر 3 تقريباً
فوق السطر:
```js
const CACHE = 'dgp-shell-v2';
```
التعليق:
```js
// هذا الـ Service Worker: يخلي الموقع يتثبت كتطبيق على الجوال، ويحفظ واجهة التطبيق عشان تفتح بسرعة
// بيانات الـ API ما تنحفظ هنا أبداً، دايماً تجي من السيرفر عشان تكون محدثة
```

---

## لو سألوك: "ليش التحقق في السيرفر مو بس في الواجهة؟"
قول لهم إن الواجهة تتحقق عشان **راحة المستخدم** (مثل 2.3)، لكن السيرفر يعيد نفس التحقق (2.7 و 2.8). والسبب إن أي أحد يقدر يتجاوز الواجهة ويرسل طلب مباشر، فالسيرفر هو **الحكم الأخير**.
