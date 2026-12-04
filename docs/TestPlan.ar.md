# خطة تجربة يدوية — CourseHub (DDD)

هذه الخطة تمر على السيناريو الكامل، وتبيّن في كل خطوة **أي Aggregate** يتغيّر، و**أي حدث** يخرج، و**أي Handler** في الوحدات الأخرى يستقبله.

## قبل البدء

- شغّل الـ API:
  ```powershell
  dotnet run --project src/Bootstrapper/CourseHub.Api --launch-profile http
  ```
  في بيئة Development تُطبَّق الـ Migrations تلقائيًا عند التشغيل، وقاعدة البيانات اسمها `CourseHubDdd`.
- جرّب من Scalar على `http://localhost:5288/scalar`، أو من Postman.
- **التوكن:** كل طلب يحتاج تسجيل دخول يرسل الهيدر `Authorization: Bearer <accessToken>`، والتوكن يأتي من `POST /users/login`.
- **انتظر 1–2 ثانية** بعد أي خطوة تُطلق حدثًا، قبل أن تتحقق من نتيجتها في وحدة أخرى. الأحداث تنتقل في الخلفية: Outbox ثم Inbox، وكل مرحلة تأخذ حوالي ثانية.
- **مسار كل حدث:**
  ```
  Aggregate.Raise(DomainEvent) → UnitOfWork.CommitAsync → OutboxInterceptor + <X>DomainEventMapper
    → <module>.OutboxMessages → OutboxProcessor → <consumer>.InboxMessages → InboxProcessor → IIntegrationEventHandler
  ```

### الفرق المهم عن مشروع Vertical Slice

لا توجد هنا استدعاءات متزامنة بين الوحدات (`ICoursesApi` و`IUsersApi` غير موجودة). كل وحدة تحتفظ بـ **نسخة محلية** (Read Model) من البيانات التي تحتاجها، وتبنيها من الأحداث:

| الوحدة | النسخة المحلية | تُبنى من |
|---|---|---|
| Enrollment | `enrollment.Students` + مقاعد الدورة `CourseSeats` | `UserRegistered`، `UserProfileUpdated`، `CoursePublished`، `CourseDetailsChanged` |
| Billing | `billing.CoursePrices` | `CoursePublished`، `CourseDetailsChanged` |
| Notifications | `notifications.Recipients`، `notifications.CourseTitles` | `UserRegistered`، `UserProfileUpdated`، `CoursePublished`، `CourseDetailsChanged` |

لذلك بعد **نشر** الدورة أو **تسجيل** طالب جديد، انتظر ثانيتين قبل الخطوة التالية.

### الـ Handlers في المشروع

كل Handlers الوحدة موجودة في ملف واحد داخل طبقة Application:
`src/Modules/<Module>/Application/IntegrationEventHandlers/IntegrationEventHandlers.cs`

| الوحدة | Handler | الأحداث | ماذا يفعل |
|---|---|---|---|
| Enrollment | `CoursePublishedHandler` | `CoursePublished` | `CourseSeats.Open`: يفتح مقاعد الدورة (ENR-06) |
| Enrollment | `CourseDetailsChangedHandler` | `CourseDetailsChanged` | `CourseSeats.ChangeCapacity` ثم يرقّي من قائمة الانتظار |
| Enrollment | `UserRegisteredHandler` / `UserProfileUpdatedHandler` | `UserRegistered` / `UserProfileUpdated` | يحفظ اسم الطالب وبريده محليًا |
| Enrollment | `PaymentSucceededHandler` | `PaymentSucceeded` | `CourseSeats.Confirm` (BIL-06) |
| Enrollment | `BillingCancellationHandler` | `PaymentFailed`، `PaymentExpired`، `RefundCompleted` | `CourseSeats.CancelBecauseOfBilling` ثم يرقّي (BIL-08، BIL-09) |
| Billing | `CoursePriceHandler` | `CoursePublished`، `CourseDetailsChanged` | يحفظ سعر الدورة محليًا |
| Billing | `EnrollmentCreatedHandler` | `EnrollmentCreated` | `Invoice.Issue` بالسعر المحفوظ (BIL-01) |
| Billing | `EnrollmentCancelledHandler` | `EnrollmentCancelled` | `Invoice.CancelIfUnpaid` (BIL-10) |
| Notifications | `RecipientHandler` | `UserRegistered`، `UserProfileUpdated` | يحفظ المستلم محليًا |
| Notifications | `CourseTitleHandler` | `CoursePublished`، `CourseDetailsChanged` | يحفظ عنوان الدورة محليًا |
| Notifications | `EnrollmentMessagesHandler` | `EnrollmentConfirmed`، `EnrollmentCancelled` | `MessageComposer` يكتب النص، ثم يُرسل ويُحفظ في `MessageLog` |

> **نصيحة:** ضع Breakpoint داخل `HandleAsync` في كل Handler، وBreakpoint آخر داخل دوال الـ Aggregate (مثل `CourseSeats.Enroll`)، لترى أين يُتخذ القرار التجاري بالضبط: في الـ Domain وليس في الـ Handler.

---

## الجزء 0 — المدرّب يضيف دورة

> لا يوجد دور Admin. المدرّب المُنشأ تلقائيًا (Seeded Instructor) هو "المدير" (USR-04، USR-06).

### 0.1 تسجيل دخول المدرّب
`POST /users/login`
```json
{ "email": "instructor@coursehub.local", "password": "Instructor#2026" }
```
- **المتوقع:** `200`، والرد فيه `accessToken`. احفظه باسم **توكن المدرّب**.

### 0.2 إضافة دورة
`POST /courses` باستخدام توكن المدرّب:
```json
{ "title": "DDD Course", "description": "Test plan", "price": 100, "capacity": 1 }
```
- **المتوقع:** `201`، والدورة `Draft` (CRS-02). احفظ `id` باسم **courseId**.
- **في الـ Domain:** `Course.Create`. لا يخرج أي حدث: الدورة المسودة لا تهم أحدًا خارج Courses.

### 0.3 نشر الدورة
`POST /courses/{courseId}/publish` باستخدام توكن المدرّب.
- **المتوقع:** `204`.
- **في الـ Domain:** `Course.Publish` يفحص القواعد (CRS-03، CRS-05) ثم يُطلق `CoursePublishedDomainEvent`.
- **الحدث:** `CoursePublished` يصل إلى **ثلاث وحدات**:
  - Enrollment ← `CoursePublishedHandler`: تُفتح المقاعد (سعة 1).
  - Billing ← `CoursePriceHandler`: يُحفظ السعر 100.
  - Notifications ← `CourseTitleHandler`: يُحفظ العنوان.
- **جرّب:** انشر مرة ثانية ← `409 Courses.AlreadyPublished`.

> **السعة 1 مقصودة:** حتى نرى قائمة الانتظار والترقية (ENR-03، ENR-04).

---

## الجزء 1 — طالبان: مقعد وقائمة انتظار

### 1.1 إنشاء حسابين
`POST /users/register` مرتين:
```json
{ "email": "student1@coursehub.local", "password": "Student#2026", "fullName": "Student One", "phoneNumber": "0591111111" }
```
```json
{ "email": "student2@coursehub.local", "password": "Student#2026", "fullName": "Student Two", "phoneNumber": "0592222222" }
```
- **المتوقع:** `201` لكل واحد. كل حساب جديد طالب تلقائيًا (USR-03).
- **الحدث:** `UserRegistered` يصل إلى Enrollment (`UserRegisteredHandler`) وNotifications (`RecipientHandler`).
- **جرّب:** نفس البريد مرة ثانية ← `409 Users.EmailTaken`.

### 1.2 تسجيل الدخول
`POST /users/login` لكل طالب. احفظ **توكن الطالب 1** و**توكن الطالب 2**.

### 1.3 الطالب 1 يسجّل في الدورة
`POST /enrollments` باستخدام توكن الطالب 1:
```json
{ "courseId": "<courseId>" }
```
- **المتوقع:** `200`، والرد `status = "Pending"`. احفظ **enrollmentId1**.
- **في الـ Domain:** `CourseSeats.Enroll`: يوجد مقعد فارغ (ENR-02)، فيُنشأ `StudentEnrollment` بحالة `Pending`.
- **الحدث:** `EnrollmentCreated` ← Billing (`EnrollmentCreatedHandler`): فاتورة `Unpaid` بمبلغ 100، مهلتها 30 دقيقة (BIL-01، BIL-04).
- **إذا ظهر `404 Enrollment.CourseNotAvailable`:** حدث النشر لم يصل بعد إلى Enrollment. انتظر ثانية وأعد المحاولة.

### 1.4 الطالب 2 يسجّل في نفس الدورة
`POST /enrollments` باستخدام توكن الطالب 2.
- **المتوقع:** `200`، والرد `status = "Waitlisted"` و`waitlistPosition = 1` (ENR-03).
- **لا يخرج أي حدث:** الانتظار في القائمة لا يحتاج فاتورة.

### 1.5 تسجيل مكرر
الطالب 1 يسجّل مرة ثانية ← `409 Enrollment.AlreadyEnrolled` (ENR-05).

---

## الجزء 2 — الطالب 1: دفع ← تأكيد ← إشعار

### 2.1 عرض الفاتورة (بعد ثانيتين)
`GET /billing/invoices` باستخدام توكن الطالب 1.
- **المتوقع:** فاتورة واحدة، `status = "Unpaid"` و`amount = 100`. احفظ **invoiceId1**.

### 2.2 الدفع
`POST /billing/invoices/{invoiceId1}/pay`
```json
{ "simulateFailure": false }
```
- **المتوقع:** `200`، والرد `status = "Paid"`.
- **في الـ Domain:** الـ Handler يسأل `invoice.EnsurePayable(now)`، ثم يستدعي البوابة الوهمية (خارج الـ Domain)، ثم يمرّر جوابها إلى `invoice.RecordPayment(outcome, now)`.
- **الحدث الأول:** `PaymentSucceeded` ← Enrollment (`PaymentSucceededHandler`): `CourseSeats.Confirm`، فيصبح التسجيل `Confirmed`.
- **الحدث الثاني (يتولّد من الأول):** `EnrollmentConfirmed` ← Notifications (`EnrollmentMessagesHandler`): رسالة تأكيد.
- **جرّب:** ادفع مرة ثانية ← `409 Billing.AlreadyPaid` (BIL-02).

### 2.3 التحقق (بعد ثانيتين)
- `GET /enrollments/mine` ← التسجيل `Confirmed`.
- `GET /notifications/mine` ← **رسالة واحدة**: `kind = "EnrollmentConfirmed"`، والعنوان `You are enrolled in "DDD Course"`.

```
Enroll ──EnrollmentCreated──▶ Billing.EnrollmentCreatedHandler            → Invoice Unpaid
Pay    ──PaymentSucceeded───▶ Enrollment.PaymentSucceededHandler          → Enrollment Confirmed
       ──EnrollmentConfirmed▶ Notifications.EnrollmentMessagesHandler     → message logged
```

---

## الجزء 3 — الطالب 1: استرداد ← المقعد ينتقل للطالب 2

### 3.1 طلب الاسترداد
`POST /billing/invoices/{invoiceId1}/refund` باستخدام توكن الطالب 1.
- **المتوقع:** `204`، لأننا داخل مهلة الـ 14 يومًا (BIL-05).
- **الحدث الأول:** `RefundCompleted` ← Enrollment (`BillingCancellationHandler`):
  - `CourseSeats.CancelBecauseOfBilling(Refunded)`: تسجيل الطالب 1 يصبح `Cancelled`.
  - المقعد تحرّر، فيُرقّى **الطالب 2** تلقائيًا ويحصل على تسجيل `Pending` جديد (ENR-04، BIL-09). كل هذا داخل نفس الـ Aggregate ونفس الـ Transaction.
- **الأحداث التالية:**
  - `EnrollmentCancelled` (`Reason = "Refunded"`):
    - Billing ← `EnrollmentCancelledHandler`: **لا يغيّر شيئًا**، لأن الفاتورة `Refunded` وليست `Unpaid`.
    - Notifications ← `EnrollmentMessagesHandler`: رسالة "تم الاسترداد".
  - `EnrollmentCreated` للطالب 2 ← Billing: فاتورة جديدة للطالب 2.

> **رسالة واحدة فقط للاسترداد:** لا يوجد Handler في Notifications لـ `RefundCompleted`. الرسالة تأتي من `EnrollmentCancelled` بسبب `Refunded`، و`MessageComposer` يختار نص الاسترداد (NTF-04).

### 3.2 التحقق (بعد ثانيتين)
- الطالب 1: `GET /enrollments/mine` ← `Cancelled`، و`cancellationReason = "Refunded"`.
- الطالب 1: `GET /billing/invoices/{invoiceId1}` ← `status = "Refunded"`، وفيه محاولة دفع ناجحة واحدة.
- الطالب 1: استرداد مرة ثانية ← `409 Billing.NotPaid`.
- الطالب 1: `GET /notifications/mine` ← **رسالتان**، الأحدث أولًا:
  1. `Your refund for "DDD Course" is complete`
  2. `You are enrolled in "DDD Course"`
- الطالب 2: `GET /enrollments/mine` ← تسجيل `Pending`، و`promotedFromWaitlist = true`، وقائمة الانتظار فارغة.

---

## الجزء 4 — الطالب 2: فشل الدفع

### 4.1 عرض الفاتورة
`GET /billing/invoices` باستخدام توكن الطالب 2. احفظ **invoiceId2**.

### 4.2 الدفع ببطاقة مرفوضة
`POST /billing/invoices/{invoiceId2}/pay`
```json
{ "simulateFailure": true }
```
- **المتوقع:** `200`، والرد `status = "Failed"` و`failureReason` فيه السبب.
- **لماذا 200 وليس خطأ؟** الطلب نجح: المحاولة سُجّلت داخل الـ Invoice، والفاتورة أُغلقت بحالة `Failed` (BIL-03). الرفض نتيجة تجارية، وليس خطأ في الطلب.
- **الحدث:** `PaymentFailed` ← Enrollment (`BillingCancellationHandler`): التسجيل `Cancelled` بسبب `PaymentFailed` (BIL-08).
- **ثم:** `EnrollmentCancelled` ← Notifications: رسالة `Your payment was declined, so your enrollment ... was cancelled`.

### 4.3 التحقق (بعد ثانيتين)
- `GET /enrollments/mine` ← `Cancelled`، و`cancellationReason = "PaymentFailed"`.
- دفع نفس الفاتورة مرة ثانية ← `409 Billing.InvoiceClosed`.

---

## (اختياري) الجزء 5 — إلغاء الطالب بنفسه، وانتهاء المهلة

### 5.1 إلغاء قبل الدفع
سجّل طالبًا ثالثًا في دورة جديدة، ثم `POST /enrollments/{enrollmentId}/cancel` قبل الدفع.
- **المتوقع:** `204`.
- `EnrollmentCancelled` (`Reason = "StudentCancelled"`) يصل إلى:
  - Billing: الفاتورة غير مدفوعة، فتصبح `Cancelled` (BIL-10).
  - Notifications: رسالة `was cancelled successfully`.

### 5.2 انتهاء مهلة الدفع
لتجربتها بسرعة، شغّل الـ API بمهلة قصيرة:
```powershell
$env:Billing__PaymentTimeout = '00:00:30'
dotnet run --project src/Bootstrapper/CourseHub.Api --launch-profile http
```
سجّل ولا تدفع. بعد 30 ثانية تقريبًا يرسل `PaymentTimeoutWorker` الأمر `ExpireOverdueInvoicesCommand`، فيستدعي `Invoice.Expire`:
- الفاتورة `Expired`، و`PaymentExpired` يلغي التسجيل (BIL-04، BIL-08).
- الرسالة: `The time to pay ran out ...`.

---

## الجزء 6 — تحقق نهائي من المدرّب

`GET /enrollments/courses/{courseId}/students` باستخدام توكن المدرّب.
- **المتوقع:** `200`، و`seatsTaken = 0`، وقائمة الطلاب فارغة: الطالب 1 استرد، والطالب 2 فشل دفعه. القائمة تعرض التسجيلات النشطة فقط (ENR-07).
- نفس الطلب بتوكن طالب ← `403 Auth.Forbidden`. بدون توكن ← `401`.

---

## رؤية ما حدث في قاعدة البيانات

```sql
USE CourseHubDdd;

SELECT Type, OccurredAt, ProcessedAt FROM courses.OutboxMessages    ORDER BY OccurredAt DESC;
SELECT Type, OccurredAt, ProcessedAt FROM enrollment.OutboxMessages ORDER BY OccurredAt DESC;
SELECT Type, OccurredAt, ProcessedAt FROM billing.OutboxMessages    ORDER BY OccurredAt DESC;

SELECT Type, ProcessedAt, Attempts, Error FROM enrollment.InboxMessages    ORDER BY OccurredAt DESC;
SELECT Type, ProcessedAt, Attempts, Error FROM billing.InboxMessages       ORDER BY OccurredAt DESC;
SELECT Type, ProcessedAt, Attempts, Error FROM notifications.InboxMessages ORDER BY OccurredAt DESC;

-- The aggregates and their inner entities
SELECT * FROM enrollment.CourseSeats;      -- SeatsTaken, Version, RowVersion
SELECT * FROM enrollment.Enrollments;      -- StudentEnrollment rows
SELECT * FROM enrollment.WaitlistEntries;
SELECT * FROM billing.Invoices;
SELECT * FROM billing.PaymentAttempts;

-- Local read models (copies of other contexts' data)
SELECT * FROM enrollment.Students;
SELECT * FROM billing.CoursePrices;
SELECT * FROM notifications.Recipients;
SELECT * FROM notifications.CourseTitles;

SELECT Kind, RecipientEmail, Subject, SentAt FROM notifications.MessageLog ORDER BY SentAt DESC;
```

- **في جداول الـ Inbox:** `ProcessedAt` له قيمة، و`Error` فارغ. إذا رأيت `Attempts > 0` مع `Error`، فقد فشل Handler ثم أُعيدت المحاولة (مثلًا حدث وصل قبل البيانات التي يحتاجها).

### عرض كل الجداول دفعة واحدة

```sql
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'SELECT ''' + s.name + N'.' + t.name + N''' AS [Table], * FROM '
             + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N';' + CHAR(13)
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE t.is_ms_shipped = 0 AND t.name <> '__EFMigrationsHistory'
ORDER BY s.name, t.name;

EXEC sp_executesql @sql;
```
