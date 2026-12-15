# دليل العرض: مناقشة GP2 النهائية

**الثلاثاء 15 ديسمبر 2026** · ملف العرض: `DGP-Final-Defense.pptx`
النص الكامل لكل شريحة مكتوب بالإنجليزي في **Speaker Notes** داخل الملف. افتحها من *View → Notes*، وفي يوم العرض استخدم **Presenter View**: الشريحة تظهر للجنة، والنوتس تظهر لك أنت بس.

---

## 1. فكرة العرض (ليش هو مختلف)

العرض كله مبني على فكرتين تربطان كل شي ببعض:

1. **العرض نفسه "تذكرة"**: الأجندة هي دورة حياة التذكرة في نظامكم:
   `NEW` (المشكلة) ← `ASSIGNED` (الحل) ← `IN PROGRESS` (البنية والتنفيذ) ← `RESOLVED` (الاختبار والديمو) ← `CLOSED` (القيود والخاتمة).
   كل شريحة فاصلة تبيّن وين وصلتوا. وأول شريحة فيها تذكرة حالتها "Ready for review"، وآخر شريحة نفس التذكرة صارت **"CLOSED ✓"**.
2. **قصة البروجكتر**: تبدأون بقصة: "الساعة 8:02، بروجكتر LAB-101 يطلع No Signal"، وتسألون اللجنة: وين يروح البلاغ؟
   وفي الديمو تصلحون **نفس البروجكتر** قدامهم. القصة تبدأ في الدقيقة الأولى وتنقفل في الديمو، وهذا اللي يخلي العرض يعلق في الذاكرة.

**كل معايير ملف القسم مغطاة:** Problem Statement (Who/What/Where/When/Why مع أدلة ومراجع)، System Structure & Implementation (معمارية + تقنيات + مكونات)، System Testing (Blackbox / Whitebox / User study + حالات + نتائج + تحديات)، System Demo (حي + ميزات + الجديد في النظام)، Limitation & Future Work، Conclusion. والألوان والتصميم مختلفة تماماً عن القالب، مثل ما طلبت.

---

## 2. توزيع الكلام والوقت

| الشرائح | المرحلة | المتكلم | الوقت التقريبي |
|---|---|---|---|
| 1–3 | الافتتاح + القصة + الأجندة | علي | 2 د |
| 4–7 | NEW: المشكلة | علي | 3.5 د |
| 8–9 | ASSIGNED: الحل | علي | 1.5 د |
| 10–15 | IN PROGRESS: البنية والتنفيذ | علي | 7 د |
| 16–19 | RESOLVED: الاختبار | أسامة | 4 د |
| 20–21 | الديمو الحي | أسامة يتكلم، علي يشغّل اللابتوب | 5–6 د |
| 22–25 | CLOSED: القيود والخاتمة | أسامة | 3 د |
| 26–28 | شرائح احتياطية (Backup) | لا تُعرض إلا إذا انسألتوا | — |

**المجموع ≈ 25 دقيقة.** اسألوا الدكتور المشرف كم الوقت المسموح بالضبط. إذا كان **15 دقيقة**:
- انقلوا شرائح **7 (The gap)** و **12 (Tech stack)** و **15 (Security)** لقسم Backup (من PowerPoint: اسحبها بعد شريحة 25).
- اختصروا الديمو إلى 3 خطوات: QR ← المساعد ← التذكرة عند الفني (وتخطوا التقييم).

> ليش علي يشغّل اللابتوب في الديمو وأسامة يتكلم؟ لأن اللي يكتب ويتكلم في نفس الوقت يتلخبط. واحد يشرح للجنة، والثاني يركّز على الضغطات.

---

## 3. سيناريو الديمو (ضغطة ضغطة)

**قبل المناقشة بساعة:**
- شغّل PostgreSQL، وبعدين: `dotnet run --project src/Dgp.Api --launch-profile postgres`
- افتح **متصفحين مختلفين** (مثلاً Chrome و Edge) حتى ما تتداخل الجلسات:
  - Chrome: سجّل دخول **student1** (الطالب فيصل)
  - Edge: سجّل دخول **tech1** (الفني فهد)
  - كلمة السر هي `DemoPassword` في `src/Dgp.Api/Data/SeedData.cs`
- كبّر المتصفح على **125%** عشان اللجنة تشوف.
- طفّي إشعارات الويندوز (Focus Assist) وأي واتساب ويب.

**الخطوات (أسامة يقول الكلام المكتوب في نوتس شريحة 20):**

| # | المتصفح | الضغطات |
|---|---|---|
| 1 | Chrome (طالب) | **Scan** ← اكتب الكود `a-prj-101` (أو افتح `localhost:5080/#/qr/a-prj-101`) ← بيطلع البروجكتر PRJ-101 والغرفة LAB-101 |
| 2 | Chrome | اختر المساعد واكتب: `The projector shows no signal` ← يقترح مقالة "No Signal" ← اضغط **No, still broken** ← **Create ticket** ← وضّح للجنة إن النموذج معبأ (الوصف، الموقع، الجهاز، الخطوات اللي جربها) ← **Submit** |
| 3 | Edge (فني) | **Queue** ← التذكرة الجديدة فوق مع شارة SLA ← افتحها ← **Assign** لنفسك ← **Start work** (In Progress) ← **Resolve** واكتب ملخص الحل (مثلاً `HDMI cable replaced and input set to HDMI 1`) |
| 4 | Chrome (طالب) | افتح التذكرة ← **Confirm & rate** ← قيّم 5 نجوم |
| 5 | Edge (فني) | **Reports** (اللوحة) ← بعدين **Audit log**، وبيّن للجنة إن كل خطوة سويناها الحين مسجلة: مين سواها ومتى |

**خطة الطوارئ:** سجّل فيديو للخطوات نفسها اليوم (Win + Alt + R في Xbox Game Bar، أو OBS)، وحطه على سطح المكتب. إذا تعطل شي، قولوا بهدوء: *"Let me show you the recorded version of the same flow"* وشغّلوه. وشريحة 21 فيها صور الشاشات.

---

## 4. تجهيزات يوم المناقشة (Checklist)

- [ ] اللابتوب فيه منفذ **HDMI** (أو معكم محوّل)، ومجرّب على بروجكتر قبل.
- [ ] الشاحن معكم، ووضع الطاقة على *Best performance*.
- [ ] الملف موجود على اللابتوب + USB + الإيميل.
- [ ] PowerPoint: *Slide Show → Use Presenter View* مفعّل.
- [ ] جرّبتوا العرض كامل **3 مرات على الأقل** مع ساعة توقيت، ومرة منها قدام المشرف (هذي من نصايح ملف القسم).
- [ ] البيانات نظيفة: إذا جربتوا الديمو كثير، شغّلوا على قاعدة بيانات جديدة حتى تكون أرقام اللوحة مرتبة.
- [ ] لبس رسمي، ووقفة ثابتة، ونظر للجنة مو للشاشة.

---

## 5. طريقة الكلام: عبارات تساعدك

- **البداية:** لا تبدأ بـ "Our project is about…". ابدأ بالقصة: *"Imagine it's 8:02…"* ووقف ثانيتين بعد السؤال.
- **الانتقال بين المراحل:** استخدموا كلمات التذكرة: *"Now that the problem is NEW, let's ASSIGN it…"* / *"Let's see if it's really RESOLVED."*
- **التسليم بين علي وأسامة:** *"Now Osama will show you how we tested all of this."* ثم أسامة: *"Thank you, Ali."*
- **الأرقام:** قلها وبعدين فسّرها: *"84.1% coverage — that means most of our business rules are executed by tests."*
- **الصراحة تكسبك:** لما تذكر قيد، قل الحل مباشرة: *"…and the fix is already designed: a PostgreSQL exclusion constraint."*
- **الختام:** *"Our ticket is now closed. Thank you, and we're happy to take your questions."*

### كيف تتعاملون مع الأسئلة
1. اسمع السؤال للآخر، لا تقاطع، وخذ ثانيتين تفكير (عادي جداً).
2. إذا السؤال مو واضح: *"Just to make sure I understand — are you asking about X?"*
3. اللي بنى الجزء يجاوب، والثاني يضيف جملة وحدة بس إذا لزم.
4. إذا ما تعرف الجواب، لا تألّف: *"That's a good point. We haven't tested that yet; our expectation is X, and it's on our future work list."*
5. لا تدافع بعصبية عن قرار. قل السبب: *"It was a trade-off: we chose X because Y."*
6. إذا فيه شريحة Backup تجاوب، افتحها: في وضع العرض اكتب رقم الشريحة واضغط Enter (مثلاً `26` ثم Enter).

---

## 6. أسئلة متوقعة من اللجنة وأجوبتها

الجواب المقترح بالإنجليزي لأن المناقشة بالإنجليزي. احفظ الفكرة، مو الكلمات.

**1. ليش ما سويتوا تطبيق جوال حقيقي (Native) مثل ما في GP1؟** → شريحة 26
> It was a deliberate scope trade-off. A second native client for two app stores would take a large share of the semester without adding functions users need. The PWA installs on the home screen, scans QR codes with the camera and saves offline drafts, and it shares one code base with the web portal. It's documented in Chapter 5, and a native app is listed as future work.

**2. ليش PostgreSQL مو MySQL؟**
> PostgreSQL has native time-zone-aware timestamps, which matter for SLA calculations, it is strongly standards-compliant, and it has a mature EF Core provider. It also supports exclusion constraints, which is exactly how we plan to close the booking concurrency gap.

**3. وش يصير لو اثنين فنيين وافقوا على حجزين متداخلين في نفس اللحظة؟**
> Today the overlap check runs in the application, so in that exact instant both could pass. The probability is low, because only technical staff approve. The fix is a PostgreSQL exclusion constraint on facility and time range, so the database itself rejects the second approval. We documented it openly as a known limitation.

**4. المساعد الذكي (AI): هل ممكن يخترع حلول غلط (Hallucination)؟**
> No, by design. Retrieval happens inside our platform: it scores the knowledge-base articles and suggests one only above a relevance threshold. The language model is optional and only rewrites the chosen article. It is instructed to use only that article. Without an API key the assistant still works with template replies. If nothing matches, it offers to create a ticket instead of guessing.

**5. كيف يحسب المساعد المقالة المناسبة؟**
> It tokenises the message, removes English and Arabic stop words, applies light stemming, then scores each article: 3 for a keyword match, 2 for a title match, 0.5 for a match in the steps, and +2 if it matches the scanned asset's category. Popularity only re-ranks articles that already pass the threshold.

**6. وش الفرق بين White-box و Black-box في مشروعكم؟**
> White-box: our 45 unit and integration tests know the code structure, and we measured 84.1% line coverage. Black-box: the 29 system test cases only look at inputs and outputs. They were derived from the requirements using equivalence partitioning and boundary values, like the back-to-back booking.

**7. ليش ما سويتوا User Acceptance Testing؟**
> We prioritised verifying every requirement first. UAT is fully planned: 18 users from all three roles, realistic tasks, the System Usability Scale, and pass criteria of 90% task completion and SUS ≥ 68. It's our first next step, together with deployment.

**8. التغطية 84%، ليش مو 100%؟ وليش الـ Controllers تغطيتها 56% بس؟**
> The core business rules are almost fully covered: Auth and SLA 100%, chatbot 98.9%, bookings 89.6%. Controllers are lower because some endpoints, like notifications and the audit log, are exercised by the system tests, which aren't included in that measurement. The LLM client is at 25% because tests deliberately run without an API key.

**9. أرقام الأداء (2–36 ms) واقعية؟**
> They're real measurements, but under ideal conditions: a powerful workstation, a local database and demo data. That's why we state it on the slide. Before production we'll repeat the load test on the real server with a semester's worth of data, using a tool like k6 or JMeter.

**10. ليش تسجيل الدخول أبطأ عملية (36 ms)؟**
> On purpose. Passwords are verified with salted PBKDF2, which is deliberately slow so stolen hashes are hard to crack. 36 milliseconds per login is a good price for that protection.

**11. كيف تحمون البيانات الشخصية (PDPL)؟**
> Access is checked twice: the role at the controller, and ownership of the record in the service. Others' records return 404, so the API doesn't even reveal they exist. Passwords are hashed, the calendar hides booking purposes from students, every key action is audited, and DTOs make sure internal fields like password hashes never leave the server.

**12. وش يمنع أحد يرفع ملف خبيث باسم صورة؟**
> Three checks before anything is written to disk: a size limit, an extension allow-list, and a check of the file's first bytes against the real signature for that type. So a renamed .exe is rejected. Files are stored under random names outside the public folder and downloaded only through an authorised call.

**13. ليش ما استخدمتوا ServiceNow أو Jira بدل ما تبنون من الصفر؟** → شريحة 7
> They're strong for IT tickets, but booking and facility readiness would need heavy, costly customisation, plus licensing and vendor dependency. Our contribution is that tickets, bookings and assets share one data model and one audit trail. That cross-module link is the gap we found in the literature.

**14. وش الشي الجديد/المبتكر في مشروعكم؟**
> Three things work together: a readiness gate that links bookings to the facility's real condition, a retrieval-first assistant that turns an unsolved chat into a pre-filled ticket with the transcript, and QR labels with opaque tokens that connect a physical device to its full history in one scan.

**15. كيف يتعامل النظام مع SLA؟**
> When a ticket is created, the SLA policy sets a first-response and a resolution deadline from its priority. Critical, for example, is 30 minutes and 4 hours. Every open ticket is classified On Track, At Risk after 75% of the window, Breached, or Met. Targets are in configuration, so the unit can change them without code.

**16. استخدمتوا Claude Code (AI) في البرمجة. كيف نتأكد إنه شغلكم؟** (سؤال وارد جداً، جاوبوا بثقة)
> We stated it openly in the report. We used it as a pair-programmer, but the design, the requirements and every decision came from our GP1 work, and every line was reviewed, run and tested by us. We can explain any part of the code. For example, the overlap rule is: two intervals overlap exactly when each starts before the other ends.
>
> (تأكد إنك فعلاً تقدر تشرح: `TicketService.StaffTransitions`، `BookingService` (شرط التداخل)، `KnowledgeBaseService` (النقاط)، `AuditService`.)

**17. وش أصعب مشكلة واجهتكم؟** → شريحة 19
> The Hijri-calendar bug: on a PC with Saudi regional settings, .NET silently formatted the ticket year as 1448. We fixed it with the invariant culture at start-up. The lesson was to test on more than one configuration.

**18. لو الجامعة تبغى تستخدمه بكرة، وش ناقص؟**
> Three things: UAT with real users, deployment on a university server behind HTTPS with backups, and the database constraint for bookings. Later, single sign-on with the KAU account would make adoption much easier.

**19. وش الفرق بين GP1 و GP2؟**
> GP1 was analysis and design: requirements, architecture, ERD, sequence diagrams and wireframes. GP2 implemented that design and verified it: every functional requirement traced to code and to a passing test.

---

## 7. آخر نصيحة

اللجنة ما تبي بس تشوف إن النظام شغّال. تبي تتأكد إنكم **فاهمين وش سويتوا وليش**. الصراحة في القيود مع ذكر الحل تعطي انطباع نضج أكثر من الادعاء إن كل شي كامل. وأهم شي: **تدرّبوا بصوت عالي**، مو بس قراءة بالعين.

بالتوفيق 🎓
