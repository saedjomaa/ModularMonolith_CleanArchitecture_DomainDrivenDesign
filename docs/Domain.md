# Domain model (strategic + tactical design)

This file is the heart of the DDD approach: the model is described here, in the business's own words, and the code follows it.
When the model changes, change this file first.

Reading order for someone learning DDD: §1 language → §2 subdomains → §3 bounded contexts → §4 context map → §5.0 rich vs anemic model → §5 aggregates → §6 events.

---

## 1. Ubiquitous language

One shared vocabulary for the business, the docs and the code. A class, method or event name **must** use these words.
The same word can mean different things in different contexts. That is normal in DDD, and it is exactly why each context has its own model.

### 1.1 Words that change meaning between contexts

| Word | Users | Courses | Enrollment | Billing | Notifications |
|---|---|---|---|---|---|
| **Student** | A registered person with a profile (name, email, phone) | — | Someone holding a seat or waiting for one (`StudentId` + local name/email copy) | The payer of an invoice (`StudentId` only) | A **Recipient** (id, name, email) |
| **Course** | — | The full catalog item: title, description, owner, price, capacity, status | **Course seats**: capacity, who holds a seat, who waits | A **priced item**: `CourseId` + price | Just a **title** in a message |
| **Instructor** | A user with the `Instructor` role | The **owner** of a course (`InstructorId`) | The person allowed to see a course's students | — | — |

### 1.2 Glossary

| Term | Context | Meaning | In code |
|---|---|---|---|
| User profile | Users | Full name, email, phone number, registration date (USR-05). | `UserProfile` |
| Draft / Published | Courses | Course status. Only published courses are visible to everyone and accept enrollments (CRS-02, CRS-06, ENR-06). | `CourseStatus` |
| Price | Courses | Between 0.01 and 1,000,000, 2 decimals (CRS-07). Optional while Draft. | `CoursePrice` |
| Capacity | Courses, Enrollment | Maximum number of seats taken (CRS-04). | `Capacity`, `SeatCapacity` |
| Seat | Enrollment | A place in a course, taken by a `Pending` or `Confirmed` enrollment (ENR-02). | `CourseSeats.SeatsTaken` |
| Enrollment | Enrollment | A student's claim on a seat: `Pending` → `Confirmed` or `Cancelled` (ENR-01). | `StudentEnrollment` |
| Waitlist | Enrollment | FIFO queue of students waiting for a seat in a full course (ENR-03). | `WaitlistEntry` |
| Promote | Enrollment | Give a freed seat to the first waiting student; they get a new `Pending` enrollment (ENR-04). | `PromoteFromWaitlist` |
| Cancellation reason | Enrollment | `StudentCancelled`, `PaymentFailed`, `PaymentExpired`, `Refunded` (BIL-08, BIL-09). | `CancellationReason` |
| Cancellation cause | Notifications | The same idea in Notifications' own words: `StudentCancelled`, `PaymentDeclined`, `PaymentTimedOut`, `Refunded` (NTF-04). | `CancellationCause` |
| Invoice | Billing | What the student owes for one enrollment. Its amount never changes (BIL-01, BIL-02). | `Invoice` |
| Payment attempt | Billing | One call to the payment gateway for an invoice, succeeded or declined (BIL-03). | `PaymentAttempt` |
| Payment window | Billing | 30 minutes from the invoice's creation (BIL-04, BIL-11). | `PaymentWindow` |
| Refund | Billing | Returning a paid invoice's money, allowed within 14 days of payment (BIL-05). | `Invoice.Refund` |
| Refund window | Billing | 14 days from payment (BIL-05). | `RefundWindow` |
| Money | shared kernel | A positive amount with 2 decimals. | `Money` |
| Message | Notifications | A sent notification, kept in the message log (NTF-02). | `Message` |

---

## 2. Subdomains (where to invest)

| Subdomain | Type | Why | Consequence for the code |
|---|---|---|---|
| Enrollment (seats + waitlist) | **Core** | The hardest rules and the platform's value: no overbooking, fair FIFO promotion | Richest model, most unit tests, careful aggregate design, optimistic concurrency |
| Courses (catalog) | Supporting | Needed, specific to us, but simple rules | One aggregate with named business rules |
| Billing | Supporting | Specific rules (windows, immutability), but not our differentiator | One aggregate with an inner entity, a port to a fake gateway |
| Users (identity, profiles) | Generic | Solved problem: ASP.NET Core Identity does it | Thin domain (profile only); Identity stays in Infrastructure |
| Notifications | Generic | Send and log messages | Thin domain; one domain service chooses the text |

> Lesson: DDD does **not** mean every module gets a deep model. Spend effort on the core.

---

## 3. Bounded contexts

One bounded context = one module = one database schema = five layer projects.

| Context | Owns (source of truth) | Schema | Local copies of other contexts' data |
|---|---|---|---|
| Users | Accounts, roles, user profiles | `users` | — |
| Courses | Course catalog: details, price, capacity, status, owner | `courses` | — |
| Enrollment | Seats, enrollments, waitlists | `enrollment` | `Students` (from Users) |
| Billing | Invoices, payment attempts, refunds | `billing` | `CoursePrices` (from Courses) |
| Notifications | Message log | `notifications` | `Recipients` (from Users), `CourseTitles` (from Courses) |

---

## 4. Context map

```
              ┌────────────┐
              │   Users    │  upstream, Open Host: UserRegistered, UserProfileUpdated
              └─────┬──────┘
                    │ events
        ┌───────────┼──────────────────────────────┐
        ▼           ▼                              ▼
┌────────────┐  ┌────────────┐  events  ┌────────────┐
│  Courses   │──▶ Enrollment │◀────────▶│  Billing   │
└─────┬──────┘  └─────┬──────┘          └────────────┘
      │ events         │ events                ▲
      │                ▼                       │ events (prices)
      │         ┌──────────────┐               │
      └────────▶│Notifications │      Courses ─┘
                └──────────────┘
```

| Upstream → Downstream | Relationship | What flows | How the downstream protects its model |
|---|---|---|---|
| Courses → Enrollment | Customer / Supplier | `CoursePublished` (owner, capacity), `CourseDetailsChanged` (capacity) | Translates the events into its own `CourseSeats` (ACL in the handlers) |
| Courses → Billing | Customer / Supplier | Course price | Keeps a local `CoursePrice` read model |
| Courses → Notifications | Customer / Supplier | Course title | Keeps a local `CourseTitle` read model |
| Users → Enrollment, Notifications | Open Host Service + Published Language | Student name, email | Local `Student` / `Recipient` read models |
| Enrollment ⇄ Billing | Partnership (they evolve together) | Enrollment created / cancelled ⇄ payment succeeded / failed / expired, refund completed | Each side reacts with its own aggregate method |
| Enrollment → Notifications | Customer / Supplier | Enrollment confirmed / cancelled (+ reason) | Translates the reason string into its own `CancellationCause` |

**Decision:** contexts communicate **only through integration events**. A context that needs another context's data keeps a **local read model** of it (eventual consistency, about 1–2 s). There are no synchronous cross-module calls (no `ICoursesApi` / `IUsersApi` as in the Vertical Slice project), so a context keeps working when another one is slow or changes its model.

Consequences you will notice:
- A student who enrolls in the first second after a course is published may get `404 Enrollment.CourseNotAvailable` until `CoursePublished` has reached Enrollment.
- If an event arrives before the data it needs (for example `EnrollmentCreated` before the course price), the handler **throws**, and the inbox retries it later.

Every integration event is a **Published Language**: a stable public record in the publisher's `IntegrationEvents` project. The consumer never uses it as its own model. It translates it in its handler (the **Anti-Corruption Layer**). Example: Enrollment publishes `EnrollmentCancelled.Reason` as a string; Notifications maps it to its own `CancellationCause` enum.

---

## 5. Aggregates (tactical design)

### 5.0 Rich model, not anemic

There are two ways to put business logic in code:

| | Anemic domain model | Rich domain model (used here) |
|---|---|---|
| The entity | Data only: public getters **and setters**, no behaviour | Data **and** the behaviour that changes it; setters are `private` |
| Business rules live in | Services / handlers around the entity (`CourseService.Publish(course)`) | The entity itself (`course.Publish(actor, now)`) |
| Invalid state | Possible: any code can write `course.Status = Published` without a price | Impossible from outside: the only way to change `Status` is a method that checks the rules first |
| Finding a rule | Search every service that touches the entity | Read the aggregate (and its `Rules/` folder) |
| Testing a rule | Needs the service and often its dependencies (repository, mocks) | `new Course(...)` → call the method → check the `Result`. No DI, no database (`tests/CourseHub.UnitTests`) |
| Language | Generic verbs: `Save`, `UpdateStatus`, `SetPrice` | Ubiquitous language: `Publish`, `Enroll`, `PromoteFromWaitlist`, `Refund` |

An anemic model is not "wrong" in general: for plain CRUD with no rules it is simpler. Martin Fowler calls it an **anti-pattern** when a project *says* it does DDD but keeps all the rules in services. Then you pay for the domain layer and get none of its protection.

What it looks like here, using `Course.Publish` (`src/Modules/Courses/Domain/Courses/Course.cs`) as the example:

```csharp
// Anemic: the handler decides, the entity obeys.
if (course.InstructorId != actor) return Forbidden;
if (course.Status == CourseStatus.Published) return Conflict;
if (course.Price is null) return Validation;
course.Status = CourseStatus.Published;   // public setter: anyone can skip the checks above
course.PublishedAt = now;

// Rich: the handler asks, the entity decides.
var result = course.Publish(actor, now);  // checks CRS-03, CRS-05 and "publish once", sets the state, raises CoursePublishedDomainEvent
```

How this project keeps the model rich:
- **Private setters** on every aggregate and entity; state changes only through methods named in the ubiquitous language (§1).
- **Business rules as classes** (`IBusinessRule` + `CheckRule`, in each aggregate's `Rules/`), checked inside the method that needs them.
- **Value objects validate themselves** (`Email`, `CoursePrice`, `Money`): an invalid value cannot be created, so the aggregate never has to check it again.
- **Factory methods** (`Course.Create`, `Invoice.Issue`, `CourseSeats.Open`) instead of public constructors, so a new aggregate starts valid.
- **Domain events are raised by the aggregate** (`Raise(...)`), not by the handler, so an event can't be forgotten or raised for a change that didn't happen.
- **Application handlers stay thin**: load the aggregate → call its method → commit (the four-step handler shape and "No business rules in handlers" in `Conventions.md`). If a handler starts holding `if` statements about business state, the rule belongs in the domain.
- **Architecture tests** keep aggregates `sealed` and the Domain free of infrastructure (`tests/CourseHub.ArchitectureTests`).

**Thin is not anemic.** Users and Notifications have small models (§2: generic subdomains), but they are still rich: `UserProfile.Update` decides whether anything changed before raising an event, and `Message.Record` and `MessageComposer` own the message rules. A model's *size* follows the subdomain's value; *where the rules live* is the same everywhere.

### Aggregate rules of thumb

- An aggregate is a **consistency boundary**: everything inside is always valid after a method call.
- One transaction changes **one** aggregate.
- Reference other aggregates **by id only** (`CourseId`, never a `Course` object).
- Keep aggregates small, unless an invariant forces them to be bigger (see `CourseSeats`).
- Each context has **its own** id types. `Enrollment.Domain.CourseId` and `Courses.Domain.CourseId` are different types; only the `Guid` crosses the boundary.

### 5.1 Users (generic)

| Aggregate | `UserProfile` (id = the Identity user id) |
|---|---|
| Value objects | `UserId`, `FullName`, `Email`, `PhoneNumber` |
| Methods | `Register(...)`, `Update(fullName, phone)` (raises an event only if something changed) |
| Rules | USR-05. USR-02 (unique email) is enforced by ASP.NET Core Identity, not by the domain. |
| Not in the domain | Passwords, tokens, roles, lockout: Identity in Infrastructure, behind the `IIdentityService` port |
| Domain events | `UserRegisteredDomainEvent`, `UserProfileUpdatedDomainEvent` |
| Integration events | `UserRegistered`, `UserProfileUpdated` |

Registering creates both the Identity user and the profile **in one transaction** (`IUsersUnitOfWork.ExecuteInTransactionAsync`).

### 5.2 Courses (supporting)

| Aggregate | `Course` |
|---|---|
| Value objects | `CourseId`, `InstructorId`, `CourseTitle`, `CourseDescription`, `CoursePrice`, `Capacity` |
| Enum | `CourseStatus` (`Draft`, `Published`) |
| Methods | `Create(...)`, `Update(actor, title, description, price, capacity)`, `Publish(actor, now)`, `IsVisibleTo(userId)` |
| Business rules (`Rules/`) | `CourseMustHaveInstructorRule` (CRS-03), `CourseMustHavePriceToBePublishedRule` (CRS-03), `CourseCanBePublishedOnlyOnceRule`, `OnlyOwnerCanChangeCourseRule` (CRS-05), `PublishedCourseMustKeepItsPriceRule` (CRS-08) |
| Domain events | `CoursePublishedDomainEvent`, `CourseDetailsChangedDomainEvent` (only when published: before that, nobody else knows the course) |
| Integration events | `CoursePublished`, `CourseDetailsChanged` |

### 5.3 Enrollment (core)

| Aggregate | `CourseSeats` (one per course, id = `CourseId`) |
|---|---|
| Entities inside | `StudentEnrollment` (status, cancellation reason, promoted-from-waitlist), `WaitlistEntry` (student, joined at) |
| Value objects | `SeatCapacity`, ids, `EnrollmentStatus`, `CancellationReason` |
| Methods | `Open(...)`, `Enroll(student, now)` → `EnrollOutcome` (enrolled **or** waitlisted), `Cancel(enrollmentId, student, now)`, `Confirm(enrollmentId, now)`, `CancelBecauseOfBilling(enrollmentId, reason, now)`, `LeaveWaitlist`, `ChangeCapacity`, `PositionOf` |
| Business rules | ENR-01 (state machine on `StudentEnrollment`), ENR-02 (`SeatsTaken` ≤ capacity), ENR-03 / ENR-04 (FIFO promotion after every freed seat), ENR-05 (`StudentCannotHoldTwoActiveEnrollmentsRule`, `StudentCannotWaitTwiceRule`), ENR-06 (seats are opened only by `CoursePublished`) |
| Concurrency | Optimistic: a `rowversion` on `CourseSeats` plus a `Version` counter changed on every change, so two simultaneous enrollments can't both take the last seat (ENR-02). |
| Domain events | `EnrollmentCreatedDomainEvent`, `EnrollmentConfirmedDomainEvent`, `EnrollmentCancelledDomainEvent(reason)` |
| Integration events | `EnrollmentCreated`, `EnrollmentConfirmed`, `EnrollmentCancelled` |

> Lesson — aggregate size: `CourseSeats` holds **all** enrollments of a course. That is bigger than "keep aggregates small", but ENR-02 and ENR-04 are invariants across all seats of a course, and only one aggregate can guarantee them in one transaction. The alternative (an `Enrollment` aggregate per student) would need a seat counter somewhere else and could overbook.

`Confirm` and `CancelBecauseOfBilling` are **idempotent**: the same event delivered twice changes nothing the second time.

### 5.4 Billing (supporting)

| Aggregate | `Invoice` |
|---|---|
| Entity inside | `PaymentAttempt` (amount, succeeded, gateway reference, failure reason, attempted at) |
| Value objects | `InvoiceId`, `Money` (shared kernel), `PaymentWindow` (30 min), `RefundWindow` (14 days), `PaymentOutcome` (the gateway's answer), `InvoiceStatus` |
| Statuses | `Unpaid` → `Paid` → `Refunded`; or `Unpaid` → `Failed` / `Expired` / `Cancelled` (closed) |
| Methods | `Issue(...)`, `EnsurePayable(now)`, `RecordPayment(outcome, now)`, `Expire(now)`, `CancelIfUnpaid(now)`, `Refund(now)` |
| Business rules (`Rules/`) | `PaidInvoiceCannotBePaidAgainRule` (BIL-02), `ClosedInvoiceCannotBePaidRule`, `PaymentMustBeWithinPaymentWindowRule` (BIL-04), `OnlyPaidInvoiceCanBeRefundedRule`, `RefundMustBeWithinRefundWindowRule` (BIL-05) |
| Port | `IPaymentGateway` (interface in Application, `FakePaymentGateway` in Infrastructure, BIL-07) |
| Domain events | `PaymentSucceeded…`, `PaymentFailed…`, `PaymentExpired…`, `RefundCompleted…DomainEvent` |
| Integration events | `PaymentSucceeded`, `PaymentFailed`, `PaymentExpired`, `RefundCompleted` |

> Lesson — why payment attempts are **inside** the invoice: paying changes the invoice's status and records the attempt; refunding depends on when it was paid. These must change together, so they are one aggregate changed in one transaction. A separate `Payment` aggregate would force either a two-aggregate transaction or eventual consistency inside Billing, for no benefit. (An early draft had `Invoice` + `Payment` + a `PaymentService` domain service; it was simplified to this.)

> Lesson — the domain never calls the gateway. The handler asks `invoice.EnsurePayable(now)`, calls the gateway (the outside world), then passes the answer in: `invoice.RecordPayment(outcome, now)`. The domain stays pure and testable.

A declined payment is **not** an HTTP error: the attempt is recorded, the invoice becomes `Failed`, and the response is `200` with `status = "Failed"`.

### 5.5 Notifications (generic)

| Aggregate | `Message` |
|---|---|
| Value objects | `Recipient` (user id, name, email), `MessageContent` (subject + body, cut to the stored lengths), `MessageKind` |
| Domain service | `MessageComposer`: chooses the text from the kind and the `CancellationCause` (NTF-01, NTF-04: a refund gives **one** message only) |
| Port | `IMessageSender` (`FakeMessageSender` logs only, NTF-03) |
| Rules | NTF-02 (every sent message is logged); one message per (enrollment, kind), enforced by a unique index and checked before sending (idempotency) |

---

## 6. Events

Two kinds, with different purposes:

| | Domain event | Integration event |
|---|---|---|
| Meaning | "Something happened in **my** model" | "Something happened that **other contexts** may care about" |
| Lives in | `<X>.Domain` (internal to the context) | `<X>.IntegrationEvents` (public, the published language) |
| Raised by | An aggregate method (`Raise(...)`) | Mapped from a domain event by `<X>DomainEventMapper` in Infrastructure |
| Delivered | Read from the aggregates when the unit of work saves | Outbox → Inbox, after commit, about 1 s later, retried |
| Handled by | (not used yet: no in-module reactions are needed) | Other contexts, `Application/IntegrationEventHandlers` |

### Main flows (command → aggregate → event → policies in other contexts)

```
[Instructor] PublishCourse ──▶ Course.Publish ──▶ CoursePublished
    Enrollment:    CoursePublishedHandler      → CourseSeats.Open
    Billing:       CoursePriceHandler          → remember the price
    Notifications: CourseTitleHandler          → remember the title

[Student] EnrollInCourse ──▶ CourseSeats.Enroll ──▶ EnrollmentCreated   (or waitlisted: no event)
    Billing:       EnrollmentCreatedHandler    → Invoice.Issue for the remembered price

[Student] PayInvoice ──▶ Invoice.RecordPayment ──▶ PaymentSucceeded | PaymentFailed
    Enrollment:    PaymentSucceededHandler     → CourseSeats.Confirm ──▶ EnrollmentConfirmed
    Enrollment:    BillingCancellationHandler  → CourseSeats.CancelBecauseOfBilling(PaymentFailed) + promote
[Timer] ExpireOverdueInvoices ──▶ Invoice.Expire ──▶ PaymentExpired
    Enrollment:    BillingCancellationHandler  → cancel (PaymentExpired) + promote

[Student] CancelEnrollment ──▶ CourseSeats.Cancel ──▶ EnrollmentCancelled (+ EnrollmentCreated for the promoted student)
    Billing:       EnrollmentCancelledHandler  → Invoice.CancelIfUnpaid
    Notifications: EnrollmentMessagesHandler   → cancellation message

[Student] RefundInvoice ──▶ Invoice.Refund ──▶ RefundCompleted
    Enrollment:    BillingCancellationHandler  → cancel (Refunded) + promote ──▶ EnrollmentCancelled
    Notifications: EnrollmentMessagesHandler   → ONE "refund complete" message (from EnrollmentCancelled)

EnrollmentConfirmed ──▶ Notifications: EnrollmentMessagesHandler → confirmation message
UserRegistered / UserProfileUpdated ──▶ Enrollment (Students), Notifications (Recipients)
CourseDetailsChanged ──▶ Enrollment (ChangeCapacity + promote), Billing (price), Notifications (title)
```

Integration event names have no suffix (`CoursePublished`, not `CoursePublishedIntegrationEvent`): the namespace `<X>.IntegrationEvents` already says what they are.
