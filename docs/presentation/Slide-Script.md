# سكربت العرض: وش تقول في كل سلايد

**المشروع:** Digital Governance Platform for Technical Services
**المناقشة:** الثلاثاء 15 ديسمبر 2026
**التوزيع:** علي يتكلم في السلايدات 1–15، وأسامة في 16–25. في الديمو أسامة يتكلم وعلي يمسك اللابتوب.
**الوقت الكلي:** تقريباً 25 دقيقة. إذا الوقت المسموح 15 دقيقة بس، تجاوزوا السلايدات 7 و 12 و 15 (خلوها للأسئلة).

## كيف تقرا هالملف
- 🎯 **الهدف:** وش لازم تطلع اللجنة فاهمته من السلايد.
- 🗣️ **وش تقول:** الكلام بالإنجليزي. **احفظ الفكرة، مو الكلمات.** إذا حفظت الكلمات بتطلع كأنك تقرا.
- 💡 **نصيحة:** طريقة الإلقاء أو حركة معينة.

**فكرة العرض كله:** العرض يمشي على دورة حياة تذكرة: NEW → ASSIGNED → IN PROGRESS → RESOLVED → CLOSED. وفي البداية قصة بروجكتر LAB-101 اللي خربان الساعة 8:02، ونصلحه قدامهم في الديمو.

---

# المرحلة 1: NEW (المشكلة) · علي

## سلايد 1: العنوان · علي · 30 ثانية
🎯 **الهدف:** يعرفون مين أنتم، واسم المشروع، والفكرة في جملة وحدة.

🗣️ **وش تقول:**
> Good morning. I am Ali Alqarni, and this is my partner Osama binkhamis. Our supervisor is Prof. Muhammad Sher Ramzan.
> Our project is the Digital Governance Platform for Technical Services.
> In one sentence: every technical request at the university gets **an owner, a deadline and a complete history.**
> We even turned our own presentation into a ticket. Its status is "Ready for review", and by the end, we hope to close it together.

💡 **نصيحة:** أشّر على كرت التذكرة لما تقول "Ready for review". هذي الجملة تكسر الجمود وتخليهم يبتسمون.

## سلايد 2: صباح عادي في الكلية (القصة) · علي · دقيقة
🎯 **الهدف:** يحسون بالمشكلة قبل ما يسمعون تعريفها.

🗣️ **وش تقول:**
> Imagine it's 8:02 in the morning. The projector in LAB-101 shows "No Signal". Fifty students are waiting.
> The lecturer reports it. But where does that report go? *(وقفة، وطالع في اللجنة)*
> Maybe a WhatsApp group, where it gets lost in the scroll. An e-mail to IT, with no reply and no reference number. A paper form, or a spreadsheet that is updated… sometimes.
> So the result is: **no owner, no deadline, no history.**
> This is exactly the problem our platform solves. Keep this projector in mind. Later, in the live demo, we will fix it in front of you.

💡 **نصيحة:** هذا أهم سلايد في البداية. **تكلم ببطء**، ووقّف ثانيتين بعد السؤال "where does that report go?".

## سلايد 3: خطة العرض · علي · 30 ثانية
🎯 **الهدف:** يعرفون وش الجاي ومين بيتكلم.

🗣️ **وش تقول:**
> Our talk follows the same lifecycle that every ticket follows in our system.
> **NEW:** the problem. **ASSIGNED:** our solution. **IN PROGRESS:** how we built it. **RESOLVED:** testing and a live demo. **CLOSED:** limitations and conclusion.
> I will present the first three stages, and Osama will take testing, the demo and the conclusion.

## سلايد 4: فاصل "The Problem" · علي · 5 ثواني
> Stage one: the problem.

## سلايد 5: تعريف المشكلة (5W) · علي · دقيقة ونص
🎯 **الهدف:** تعريف رسمي للمشكلة يجاوب على مين ووش ووين ومتى وليش.

🗣️ **وش تقول:**
> Formally, our problem is this: support requests, lab bookings and equipment readiness are handled through e-mail, chat, paper and spreadsheets. So nobody can say who owns a request, when it will be fixed, or how well the service performs.
> **Who** has a stake? Students, academic staff, and the technical staff of the Technical Environment Unit.
> **What** is the problem? No single record: ownership is unclear, history is lost, and service levels can't be measured.
> **Where?** Labs, classrooms and shared facilities across FCIT.
> **When?** Every day, and usually at the worst moment, in the middle of a lecture.
> **Why** does it matter? Downtime disrupts teaching, reports are built by hand, and Saudi Arabia's Digital Government Strategy 2023–2030 asks for services that are governed and measurable, not just online.

💡 **نصيحة:** أشّر على كل مربع وأنت تقول Who / What / Where...

## سلايد 6: الأدلة (الأرقام) · علي · دقيقة
🎯 **الهدف:** المشكلة مو رأيكم، عليها أرقام من دراسات.

🗣️ **وش تقول:**
> These are not just our opinions. Research shows that fragmented IT service desks can take **up to 30% longer** to resolve requests, because of context switching and lost history.
> And the Jisc surveys show how common the triggers are: **60%** of students struggle with Wi-Fi, **55%** of teaching staff face Wi-Fi problems while teaching, and **47%** have difficulty accessing digital systems.
> To be transparent: the Jisc data is from UK universities. We use it as an external benchmark that shows the pattern, not as a measurement of FCIT.

💡 **نصيحة:** جملة "To be transparent" مهمة. تحميك من سؤال "ليش أرقام بريطانية؟". ولو سألوا ليش ما فيه أرقام محلية، قل: *"Before our platform there were no digital logs at the TEU to measure. That is part of the problem itself."*

## سلايد 7: الفجوة (الأنظمة الموجودة) · علي · دقيقة
🎯 **الهدف:** ليش ما استخدمتوا منتج جاهز.

🗣️ **وش تقول:**
> Why not just use an existing product? We analysed four categories.
> ITSM platforms like **ServiceNow** are strong at tickets, but booking and readiness need expensive customisation. Asset tools like **Snipe-IT** track inventory, but users have no request journey. Booking tools prevent conflicts, but have no incident tracking or audit. And e-mail and spreadsheets have no traceability at all.
> The real gap is on the right: nobody connects **ticket, facility, asset, booking impact and closure evidence.** We built one platform where all five live in one data model with one audit trail.

💡 **نصيحة:** إذا الوقت ضيق، هذا السلايد يتجاوز.

---

# المرحلة 2: ASSIGNED (الحل) · علي

## سلايد 8: فاصل "Our Solution" · علي · 5 ثواني
> Stage two: our solution.

## سلايد 9: ثلاث أدوار وست وحدات · علي · دقيقة ونص
🎯 **الهدف:** يشوفون النظام كامل بنظرة وحدة، ويفهمون إن الوحدات **مترابطة**.

🗣️ **وش تقول:**
> Our aim was to design, build and evaluate one governed platform where every request has an owner, a traceable history and measurable performance.
> It serves **three roles.** A **student** asks the assistant, scans a QR label, reports issues and rates the fix. **Academic staff** book labs on a live calendar. **Technical staff** work a prioritised queue, decide bookings, keep assets ready and read the KPIs.
> Behind them are **six connected modules:** ticketing with SLA deadlines, lab booking with conflict prevention, asset readiness with QR labels, an AI troubleshooting assistant, a live dashboard, and audit and security across everything.
> The key word is **"connected"**: the modules share one data model. That is our main contribution.

💡 **نصيحة:** شدّد على كلمة **connected**. هي جواب سؤال "وش الجديد في مشروعكم؟".

---

# المرحلة 3: IN PROGRESS (البناء) · علي

## سلايد 10: فاصل "Structure & Implementation" · علي · 5 ثواني
> Stage three: how we structured and built it.

## سلايد 11: المعمارية · علي · دقيقة ونص
🎯 **الهدف:** النظام ثلاث طبقات، والقواعد كلها في مكان واحد (الـ Services).

🗣️ **وش تقول** (من اليسار لليمين):
> This is our architecture: a classic **three-tier** client–server design.
> **On the left**, two clients: a web portal, and an installable **PWA** for phones, with camera QR scanning and offline drafts. Both talk to the server over **HTTPS**, through a **REST API**, and every request carries a **JWT** token.
> **In the middle**, the **ASP.NET Core 10** Web API. Requests enter through **12 thin controllers** with **52 endpoints**, which only check the role. **Every business rule lives in the services layer**: tickets, bookings, the SLA policy, audit and so on. Below that, **Entity Framework Core** talks to the database using parameterised queries only.
> **On the right**, **PostgreSQL 18** with **18 tables**: the single source of truth.
> The AI model is **dashed on purpose**: it's optional. It only rewrites a knowledge-base article into a friendly reply. If it's unavailable, the assistant still works.

💡 **نصيحة:** أشّر على الرسمة وأنت تمشي يسار ← وسط ← يمين. قل جملة *"every business rule lives in the services"* ببطء.

## سلايد 12: التقنيات · علي · دقيقة
🎯 **الهدف:** التقنيات معروفة ومدعومة، وحجم الشغل واضح بالأرقام.

🗣️ **وش تقول:**
> We kept the technology proposed in GP1 and settled the open choices.
> **C# and ASP.NET Core 10** give us authentication, authorisation, validation and rate limiting in one well-documented framework. We chose **PostgreSQL** over MySQL because it has native time-zone-aware timestamps, which matter for SLA calculations.
> For mobile we delivered a **Progressive Web App**. I'll explain that trade-off in the limitations.
> The size: **18 tables, 52 endpoints, about 3,500 lines of C# plus 1,600 of JavaScript**, built in **7 vertical slices**. Each slice was finished end to end, from database to screen, with its tests, before the next one.
> We used **Claude Code** as an AI pair-programmer. Every line was reviewed, run and tested by us.

💡 **نصيحة:** جملة Claude Code قلها بثقة وبوضوح، لا تخبيها. الأفضل إنكم أنتم تذكرونها قبل ما يسألون.

## سلايد 13: محرك الحوكمة · علي · دقيقة ونص
🎯 **الهدف:** القواعد في السيرفر، مو في الشاشة. يعني ما أحد يقدر يتجاوزها.

🗣️ **وش تقول:**
> This is the heart of governance: **the rules live in the server, not in the screen.**
> Every ticket follows this **state machine:** New, Assigned, In Progress, Resolved, Closed. A technician cannot jump, for example from Assigned straight to Closed. The API answers **409 Conflict.** A ticket cannot be resolved without a **written summary**, and **only the requester** can confirm it's closed. If the fix didn't work, the requester reopens it with a reason, and that counts in the **reopen-rate KPI.**
> When a ticket is created, the **SLA policy** sets two deadlines from its priority. For Critical: first response in **30 minutes**, resolution in **4 hours.**
> Every open ticket is classified **On Track**, **At Risk** when 75% of the time is used, **Breached**, or **Met.** These targets are in configuration, so the unit can change them without touching code.

💡 **نصيحة:** أشّر على الأسهم في الـ state machine وأنت تقرا الحالات.

## سلايد 14: القواعد اللي تربط الوحدات · علي · دقيقة ونص
🎯 **الهدف:** وش اللي يخلي النظام أكثر من أربع أدوات منفصلة.

🗣️ **وش تقول:**
> What makes the platform more than four separate tools are the rules that **connect** the modules.
> **Bookings:** two time windows overlap exactly when each one starts before the other ends. A booking that starts exactly when another ends is allowed. The check runs again at approval, and every blocked attempt is audited.
> **Readiness gate:** if a lab is Not Ready, a booking can't be approved unless the technician makes an **audited override**, and lecturers with bookings in the next 14 days are notified.
> The **AI assistant is retrieval-first:** it scores knowledge-base articles: a keyword match scores 3, a title match 2, a match in the steps 0.5. Below a threshold, it offers a ticket **instead of inventing a fix.**
> **QR labels** contain a random token, not a database ID, so nobody can guess other records. And an unsolved chat becomes a **pre-filled ticket** with the full transcript, so the technician never asks the same questions again.

## سلايد 15: الأمان والخصوصية · علي · دقيقة ← وبعدها تسلّم لأسامة
🎯 **الهدف:** الأمان مصمم من البداية، مو مضاف بالآخر.

🗣️ **وش تقول:**
> Because the platform stores personal data, security was designed in from the start, following the **OWASP Top 10** and the Saudi **PDPL** principles.
> The most important rule: **authorisation is checked twice.** The controller checks the role, and the service checks that the record belongs to the user. If a student asks for another student's ticket, the answer is **404**, as if it doesn't exist.
> Passwords are stored as **salted PBKDF2 hashes**, login is **rate-limited**, all database access is **parameterised**, uploads are checked by their **real file signature** (so a renamed .exe can't pass as an image), and every key action is **audited** in the same transaction as the change itself.
> Now Osama will show you how we tested all of this.

💡 **نصيحة:** جملة التسليم لأسامة لازم تكون واضحة، وطالع فيه وأنت تقولها.

---

# المرحلة 4: RESOLVED (الاختبار والديمو) · أسامة

## سلايد 16: فاصل "System Testing" · أسامة · 5 ثواني
> Thank you, Ali. Stage four: is it resolved? Let's look at the testing.

## سلايد 17: طرق الاختبار · أسامة · دقيقة ونص
🎯 **الهدف:** استخدمنا الثلاث طرق: White-box و Black-box و User study.

🗣️ **وش تقول:**
> We used three testing methodologies.
> **White-box:** tests that know the code. **45 automated tests:** 13 unit and 32 integration. The integration tests start the real API in memory and send real HTTP requests, so they test routing, security, rules and the database together. They cover **84.1%** of the backend.
> **Black-box:** tests that only see behaviour. We derived **29 system test cases**, with 69 checks, from the 30 functional requirements, and ran them on PostgreSQL. Each rule has a positive and a negative case, and we used **boundary values.** For example, a booking that starts exactly when another ends must be accepted.
> **User study:** to be honest, user acceptance testing is **planned but not yet done.** The plan is 18 real users from all three roles, with success criteria of at least 90% task completion and a SUS score of at least 68.

💡 **نصيحة:** كلمة "to be honest" عن الـ UAT مهمة. الصراحة هنا أحسن من إنهم يكتشفونها بأنفسهم.

## سلايد 18: النتائج · أسامة · دقيقة ونص
🎯 **الهدف:** كل الاختبارات نجحت، والأداء ممتاز، مع صراحة عن ظروف القياس.

🗣️ **وش تقول:**
> All **45 automated tests passed**, all **29 system cases passed** on PostgreSQL, **84.1%** of the backend is covered, and under **20 simultaneous users** there were **zero errors**, at about 1,450 requests per second.
> On the right, the median response times: every operation is between **2.2 and 36.2 milliseconds**, far below the 100-millisecond limit where a response feels instant.
> Login is the slowest, and that's **intentional:** password hashing is deliberately slow, so stolen hashes are hard to crack.
> These were measured on our development machine with a local database, so we plan to repeat the load test on the real server.

## سلايد 19: الأخطاء اللي لقيناها · أسامة · دقيقة
🎯 **الهدف:** الاختبار كان حقيقي ولقى أخطاء فعلية، وكلها تصلحت.

🗣️ **وش تقول:**
> Testing found **six defects**, and all of them are fixed.
> The one we remember most: on a computer with Saudi regional settings, .NET silently used the **Hijri calendar**, so our first ticket was numbered **TCK-1448** instead of TCK-2026. We fixed it by setting the culture to invariant at start-up, and system test ST-06 now confirms it.
> The lesson: **test on more than one configuration.**
> The others were smaller: timestamps between SQLite and PostgreSQL, the assistant once suggesting an unrelated article, word stemming, the login rate limit during tests, and date formats in Arabic browsers.
> For every bug we could reproduce, we wrote a test first, so it can't silently come back.

💡 **نصيحة:** قصة البق الهجري تخلي اللجنة تتفاعل. قلها كقصة، مو كقائمة.

## سلايد 20: الديمو المباشر · أسامة يتكلم، علي يمسك اللابتوب · 5 دقايق
🎯 **الهدف:** نقفل القصة اللي بدأناها: بروجكتر LAB-101 يتصلح قدامهم.

🗣️ **وش تقول:**
> Now let's close the loop. Remember the projector in LAB-101 at 8:02?
> **1)** I'm Faisal, a student. I scan the QR label on the projector, and the system already knows the asset PRJ-101 and the room.
> **2)** The assistant suggests the documented "No Signal" fix. Let's say it didn't work: I click **"No, still broken"**. The ticket is pre-filled: description, location, asset, the steps I tried. I just submit it.
> **3)** Now I'm Fahad, the technician, in a second browser. The ticket is in my queue with an SLA badge. I **assign** it, click **Start work**, and **resolve** it with a summary.
> **4)** Back to the student: **confirm the fix** and rate it five stars.
> **5)** Finally the dashboard and the audit log: every step we just did is recorded, with who did it and when.
> So in a few minutes, that complaint got **an owner, a deadline, and a complete history.**

💡 **نصيحة:**
- الضغطات بالتفصيل في `Presenter-Guide.md` (القسم 3).
- **امسح الملصق المطبوع قدامهم بالجوال.** هذي اللحظة اللي تعلق في بالهم.
- إذا تعطل شي، لا تتوتر. قل *"Let me show you the recorded version"* وشغّل الفيديو، أو روح لسلايد 21.
- آخر جملة ترجع لجملة سلايد 1 (owner, deadline, history). هذا يقفل الدائرة.

## سلايد 21: صور الشاشات · أسامة · 30 ثانية (أو تجاوزه)
- **إذا الديمو مشى تمام:** قل *"Here are the main screens for reference"* وكمّل.
- **إذا الديمو فشل:** امش على الصور بنفس ترتيب الديمو: المساعد، بعدين شاشة الفني، بعدين التقويم، بعدين الداشبورد، بعدين نسخة الجوال.

---

# المرحلة 5: CLOSED (الخاتمة) · أسامة

## سلايد 22: فاصل "Limitations & Conclusion" · أسامة · 5 ثواني
> Final stage: closing the ticket.

## سلايد 23: القيود والخطة الجاية · أسامة · دقيقة ونص
🎯 **الهدف:** تعرفون حدود مشروعكم، وعندكم خطة واضحة.

🗣️ **وش تقول:**
> We want to be honest about the limits.
> The system is verified against its specification, but **not yet validated by real users.** That's the planned UAT. It runs in a development environment, not yet on a university server.
> One known edge case: if two technicians approve two overlapping bookings at **exactly the same instant**, both could pass, because the check is in the application. The fix is a **PostgreSQL exclusion constraint**, so the database itself rejects the second one.
> SLA deadlines use calendar time, not working hours. And the assistant uses keyword search, with in-app notifications instead of phone push.
> **Next:** UAT, deployment with HTTPS, the database constraint and a CI pipeline. **Medium term:** KAU single sign-on, push notifications, semantic search. **Long term:** predictive maintenance from the fault history we already collect, IoT readiness sensors, and extending it to other university units.

💡 **نصيحة:** اللجان تحب الصراحة في القيود. لا تعتذر، قلها بثقة لأن عندكم حل لكل واحد.

## سلايد 24: الخلاصة · أسامة · دقيقة
🎯 **الهدف:** قبل وبعد، والإنجاز بالأرقام.

🗣️ **وش تقول:**
> To conclude. **Before:** requests travelled through e-mail, WhatsApp, paper and spreadsheets: no owner, no deadline, no history.
> **After:** one platform for three roles, where every request has an owner, an SLA deadline, a complete audit trail, and appears on a live dashboard.
> We achieved **all seven objectives** and implemented and verified **all thirty functional requirements.** Our main contribution is that ticketing, booking and asset readiness, usually three separate products, share **one data model and one audit trail.**
> The bigger idea: **governance becomes a by-product of daily work.** Staff just do their job, and the platform produces the reliable data that Saudi Arabia's digital transformation asks for.

## سلايد 25: شكراً · أسامة · 15 ثانية
🗣️ **وش تقول:**
> Our ticket is now **closed.** Resolution summary: platform designed, built, tested and documented. Thank you for listening, and we're happy to take your questions.

💡 **نصيحة:** وقفوا جنب بعض. في الأسئلة، **اللي بنى الجزء هو اللي يجاوب**، والثاني يضيف جملة وحدة بالكثير.

## سلايدات الاحتياط (26–28): لا تعرضونها إلا إذا انسألتوا
| السلايد | متى تفتحه | الجملة الأساسية |
|---|---|---|
| **26** قرارات GP1 ← GP2 | "ليش غيرتوا التصميم؟" أو "ليش مو تطبيق Native؟" | *"Every change was a deliberate trade-off, recorded in Chapter 5, and none of them removed a function users need."* |
| **27** تتبع المتطلبات | "كيف تعرفون إن كل المتطلبات تحققت؟" | *"Every functional requirement is traced to at least one passing system test, and most also to an automated integration test."* |
| **28** مخطط قاعدة البيانات | أي سؤال عن قاعدة البيانات | *"The GP1 ERD is implemented as 18 PostgreSQL tables through EF Core migrations. GP2 added KnowledgeArticle, ChatbotSession, QrCode and TicketAttachment after the GP1 feedback."* |

---

# الأسئلة المتوقعة مع الأجوبة

**قبل الأسئلة:**
- **اسمع السؤال للآخر** ولا تقاطع. وإذا ما فهمت، قل: *"Could you please repeat the question?"* ما فيها شي.
- **ابدأ بالجواب المباشر**، بعدين السبب، بعدين مثال إذا فيه. لا تلف وتدور.
- **إذا ما تعرف:** قل *"That's a good point. We haven't covered it yet, but we would approach it by…"*. لا تألّف.
- الجواب بالإنجليزي، وتحته معناه بالعربي عشان تفهم الفكرة. **احفظ الفكرة، مو الكلمات.**

## أسئلة عن الفكرة والقرارات

**1. وش الجديد أو المبتكر في مشروعكم؟** (سلايد 9 و 14)
> Three things work together: a **readiness gate** that links bookings to the facility's real condition, a **retrieval-first assistant** that turns an unsolved chat into a pre-filled ticket, and **QR labels** that connect a physical device to its full history in one scan. Above all, tickets, bookings and assets share one data model and one audit trail.

*المعنى: الجديد هو الربط بين الوحدات، مو كل وحدة لحالها.*

**2. ليش ما استخدمتوا ServiceNow أو Jira بدل ما تبنون من الصفر؟** (سلايد 7)
> They're strong for IT tickets, but booking and facility readiness would need heavy, costly customisation, plus licensing and vendor dependency. Our contribution is the cross-module link between tickets, bookings and assets. That's the gap we found.

*المعنى: غالية وتحتاج تعديل كثير، والربط اللي سويناه مو موجود فيها.*

**3. ليش ما سويتوا تطبيق جوال حقيقي (Native) زي ما في GP1؟** (سلايد 26)
> It was a deliberate scope trade-off. A native app for two app stores would take a large share of the semester without adding functions users need. The PWA installs on the home screen, scans QR codes with the camera and saves offline drafts, with one code base. A native app is listed as future work.

*المعنى: قرار مدروس. الـ PWA يسوي نفس الشغل بكود واحد.*

**4. وش الفرق بين GP1 و GP2؟**
> GP1 was analysis and design: requirements, architecture, ERD, sequence diagrams and wireframes. GP2 implemented that design and verified it: every functional requirement is traced to code and to a passing test.

*المعنى: GP1 تصميم، و GP2 تنفيذ واختبار.*

**5. لو الجامعة تبي تستخدمه بكرة، وش ناقص؟**
> Three things: UAT with real users, deployment on a university server behind HTTPS with backups, and the database constraint for bookings. Later, KAU single sign-on would make adoption much easier.

*المعنى: اختبار مستخدمين، وسيرفر رسمي، وقيد قاعدة البيانات.*

## أسئلة عن المعمارية والتقنية

**6. ليش ثلاث طبقات؟** (سلايد 11)
> Separation of concerns. Each layer can change on its own. Because all rules are in the services, we can test them without the user interface, and a new client, like a native app, could reuse the same API.

*المعنى: كل طبقة مستقلة، والقواعد تتختبر لحالها.*

**7. ليش PostgreSQL مو MySQL؟**
> PostgreSQL has native time-zone-aware timestamps, which matter for SLA calculations. It has a mature EF Core provider, and it supports **exclusion constraints**, which is exactly how we plan to close the booking concurrency gap.

*المعنى: يتعامل مع الوقت صح، وفيه القيد اللي نحتاجه للحجوزات.*

**8. وش هو JWT وكيف يشتغل عندكم؟**
> After a successful login, the server issues a signed token that contains the user's ID and role, valid for 8 hours. The browser sends it with every request, and the server checks the signature and expiry before doing anything. Because it's signed, nobody can change their role inside it.

*المعنى: توكن موقّع فيه الدور، وما أحد يقدر يعدّله.*

**9. ليش ما استخدمتوا React أو Angular؟**
> The interface is not complex enough to need one. Plain JavaScript modules with Bootstrap gave us a small bundle, no build step, and they work well with a strict Content Security Policy.

*المعنى: الواجهة بسيطة، فما احتجنا Framework.*

**10. وين يصير التحقق من الصلاحيات؟**
> Twice. The controller checks the role with `[Authorize(Roles = …)]`, and the service checks ownership of the record. Others' records return 404, so the API doesn't even reveal they exist.

*المعنى: مرتين: الدور، وملكية السجل.*

**11. ليش التحقق في السيرفر مو بس في الواجهة؟**
> The interface validates for the user's convenience, but anyone can bypass it and call the API directly. So the server repeats every check and is the final authority.

*المعنى: الواجهة تنتجاوز بسهولة، فالسيرفر هو الحكم.*

## أسئلة عن القواعد

**12. كيف يتعامل النظام مع الـ SLA؟** (سلايد 13)
> When a ticket is created, the SLA policy sets a first-response and a resolution deadline from its priority. Critical, for example, is 30 minutes and 4 hours. Every open ticket is On Track, At Risk after 75% of the window, Breached, or Met. Targets are in configuration.

*المعنى: الأولوية تحدد موعدين، وكل تذكرة لها حالة.*

**13. كيف تمنعون تعارض الحجوزات؟** (سلايد 14)
> Two bookings overlap when each one starts before the other ends. We check against approved bookings when the request is made and again at approval. Back-to-back bookings are allowed, and every blocked attempt is audited.

*المعنى: معادلة التداخل، والتحقق مرتين.*

**14. وش يصير لو فنيين اثنين وافقوا على حجزين متداخلين في نفس اللحظة؟** (سلايد 23)
> Today the check runs in the application, so in that exact instant both could pass. The probability is low, because only technical staff approve. The fix is a PostgreSQL exclusion constraint on facility and time range, so the database itself rejects the second one. We documented it as a known limitation.

*المعنى: حالة نادرة، نعرفها، وحلها قيد في قاعدة البيانات.*

**15. ليش الـ QR فيه كود عشوائي مو رقم الجهاز؟**
> If the label held the database ID, someone could change the number and reach other records. A random token can't be guessed, and every scan is logged with the user and the time.

*المعنى: عشان ما أحد يخمّن أجهزة ثانية، وكل مسح يتسجل.*

## أسئلة عن الذكاء الاصطناعي

**16. هل المساعد ممكن يألّف حلول غلط (Hallucination)؟**
> No, by design. Retrieval happens inside our platform: it suggests an article only above a relevance threshold. The language model is optional and only rewrites the chosen article. Without an API key, the assistant still works with template replies. If nothing matches, it offers a ticket instead of guessing.

*المعنى: البوت يعتمد على مقالات موثقة بس، والـ AI يصيغ الكلام فقط.*

**17. كيف يختار المساعد المقالة المناسبة؟**
> It tokenises the message, removes stop words, applies light stemming, then scores each article: 3 for a keyword match, 2 for a title match, 0.5 for a match in the steps, and +2 if it matches the scanned asset's category. Popularity only re-ranks articles that already pass the threshold.

*المعنى: نظام نقاط، وأعلى مقالة فوق الحد تنعرض.*

**18. وش يصير لو الذكاء الاصطناعي وقف أو ما فيه نت؟**
> The assistant keeps working. It falls back to a template reply built from the same article, so the user still gets the documented steps.

*المعنى: يرد برد جاهز من نفس المقالة.*

## أسئلة عن الأمان

**19. كيف تحمون البيانات الشخصية (PDPL)؟**
> Access is checked twice, others' records return 404, passwords are hashed, the calendar hides booking purposes from other users, every key action is audited, and DTOs make sure internal fields like password hashes never leave the server.

*المعنى: صلاحيات مزدوجة، وتشفير، وإخفاء البيانات اللي ما تخص المستخدم.*

**20. كيف تخزنون الباسوردات؟**
> Never as plain text. We use salted PBKDF2 hashes through ASP.NET Core Identity's password hasher. Login is also limited to 10 attempts per minute to stop brute-force attacks.

*المعنى: Hash مع Salt، وحد للمحاولات.*

**21. وش يمنع أحد يرفع ملف خبيث باسم صورة؟**
> Three checks before anything is written: a size limit, an extension allow-list, and a check of the file's first bytes against the real signature. So a renamed .exe is rejected. Files get random names outside the public folder and are downloaded only through an authorised call.

*المعنى: نتحقق من محتوى الملف الحقيقي، مو بس من اسمه.*

**22. كيف تمنعون SQL Injection؟**
> We never build SQL strings. All database access goes through Entity Framework Core with parameterised queries, so user input is always treated as data, never as code.

*المعنى: EF Core يفصل المدخلات عن الأوامر.*

## أسئلة عن الاختبار

**23. وش الفرق بين White-box و Black-box في مشروعكم؟**
> White-box: our 45 unit and integration tests know the code structure, with 84.1% line coverage. Black-box: the 29 system test cases only look at inputs and outputs. They were derived from the requirements using equivalence partitioning and boundary values, like the back-to-back booking.

*المعنى: الأول يعرف الكود، والثاني يختبر السلوك من برا.*

**24. ليش ما سويتوا User Acceptance Testing؟**
> We prioritised verifying every requirement first. UAT is fully planned: 18 users from all three roles, realistic tasks, the System Usability Scale, and pass criteria of 90% task completion and SUS ≥ 68. It's our first next step.

*المعنى: خططنا له بالتفصيل، وهو أول خطوة جاية.*

**25. التغطية 84%، ليش مو 100%؟**
> The core business rules are almost fully covered: Auth and SLA 100%, chatbot 98.9%, bookings 89.6%. Controllers are lower because some endpoints are exercised by the system tests, which aren't in that measurement. The LLM client is at 25% because tests deliberately run without an API key.

*المعنى: القواعد المهمة مغطاة تقريباً كلها، والناقص له سبب.*

**26. أرقام الأداء (2–36 ms) واقعية؟**
> They're real measurements, but under ideal conditions: a powerful workstation, a local database and demo data. That's why we say so on the slide. Before production, we'll repeat the load test on the real server with realistic data.

*المعنى: حقيقية، بس في ظروف مثالية، وبنعيدها على السيرفر.*

**27. ليش تسجيل الدخول أبطأ عملية؟**
> On purpose. PBKDF2 is deliberately slow, so stolen hashes are hard to crack. 36 milliseconds per login is a good price for that protection.

*المعنى: البطء مقصود للأمان.*

**28. وش أصعب مشكلة واجهتكم؟** (سلايد 19)
> The Hijri-calendar bug. On a PC with Saudi regional settings, .NET silently formatted the ticket year as 1448. We fixed it with the invariant culture at start-up. The lesson was to test on more than one configuration.

*المعنى: قصة البق الهجري.*

## أسئلة عن الشغل نفسه

**29. استخدمتوا Claude Code في البرمجة. كيف نتأكد إنه شغلكم؟** (سؤال وارد جداً، جاوبوا بثقة)
> We stated it openly in the report. We used it as a pair-programmer, but the design, the requirements and every decision came from our GP1 work, and every line was reviewed, run and tested by us. We can explain any part of the code. For example, the overlap rule is: two intervals overlap exactly when each starts before the other ends.

*المعنى: أداة مساعدة، والتصميم والقرارات والمراجعة كلها منا.*
**لازم تكونون جاهزين تفتحون الكود وتشرحونه.** التعليقات العربية اللي حطيناها تساعدكم، خصوصاً في `TicketService` و `BookingService` و `ChatbotService` و `AuditService`.

**30. وريني في الكود وين ...؟**
افتح الملف وامش مع التعليقات العربية بالترتيب:

| يطلبون | افتح |
|---|---|
| الحجز ومنع التعارض | `Services/BookingService.cs` |
| حالات التذكرة | `Services/TicketService.cs` (`StaffTransitions`) |
| الـ SLA | `Services/SlaPolicy.cs` |
| الشات بوت | `Services/ChatbotService.cs` |
| الـ QR | `Services/QrService.cs` |
| تسجيل الدخول | `Services/AuthService.cs` |
| الأمان والإعدادات | `Program.cs` |

---

## آخر كلمة
اللجنة ما تبي تشوف إنكم حافظين، تبي تشوف إنكم **فاهمين**. وأنتم بنيتوا النظام وتعرفونه أكثر من أي أحد في القاعة، فتكلموا بثقة. بالتوفيق 🎓
