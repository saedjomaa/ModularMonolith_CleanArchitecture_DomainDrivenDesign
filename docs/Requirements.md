# Requirements — Course Platform

Source of truth for business rules. If code and this file disagree, this file wins — or ask the user to change it.

The rules are the same as in `../ModularMonolith_VerticalSliceArchitecture/docs/Requirements.md`: this project changes the architecture, not the business. The words used here are the **ubiquitous language**; their exact meaning is in `Domain.md` §1.

## 1. Overview

- Backend-only **ASP.NET Core Web API** on **.NET 11**.
- Manages courses, instructors, students, enrollments, invoices, payments, refunds and notifications.

## 2. Actors and roles

| Role | Who | Can do |
|---|---|---|
| `Student` | Regular registered user | Browse published courses, enroll, cancel, pay, request refunds, see own enrollments and invoices |
| `Instructor` | The "Admin" of the system | Create courses, set prices and capacity, publish, see students enrolled in **their own** courses only |

- Authentication: **ASP.NET Core Identity**; the **email** is the login name.
- Each student has a profile.

## 3. Modules and business rules

Each rule has an ID. Code comments and tests reference these IDs (e.g. `// ENR-02`).

### 3.1 Users

- **USR-01** Users register and log in with email + password (Identity bearer token endpoints).
- **USR-02** Email is unique.
- **USR-03** Roles: `Student`, `Instructor`. New registrations are `Student`.
- **USR-04** A default instructor account is seeded for development.
- **USR-05** A student has a profile (full name, email, phone number, registration date).
- **USR-06** An existing instructor can promote a user to `Instructor`. There is no separate Admin role.

### 3.2 Courses

- **CRS-01** A course has: title, description, instructor, price, status, capacity.
- **CRS-02** Status is `Draft` or `Published`. New courses start as `Draft`.
- **CRS-03** A course **cannot be published without a price and an instructor**.
- **CRS-04** Capacity is a positive integer = the maximum number of confirmed + pending enrollments.
- **CRS-05** Only the owning instructor can edit, price or publish a course.
- **CRS-06** Students see only `Published` courses.
- **CRS-07** The price is between 0.01 and 1,000,000, with 2 decimals. There are no free courses. *(Confirmed 2026-11-28.)*
- **CRS-08** A published course can still be edited (title, description, price, capacity), but can't lose its price (CRS-03). *(Confirmed 2026-11-28.)*
- **CRS-09** The catalog (`GET /courses`, `GET /courses/{id}`) is public. A draft returns 404 to everyone except its owner (CRS-06). *(Confirmed 2026-11-28.)*

### 3.3 Enrollment

- **ENR-01** An enrollment's states: `Pending` → `Confirmed` or `Cancelled`. No other transitions.
- **ENR-02** Seats taken (`Pending` + `Confirmed`) **never exceed** the course capacity, including under concurrent requests.
- **ENR-03** When the course is full, the student joins the **waitlist** (first-in, first-out).
- **ENR-04** When an enrollment is cancelled, the **first student on the waitlist** takes the seat (becomes a `Pending` enrollment).
- **ENR-05** A student can't hold more than one active enrollment or waitlist entry for the same course.
- **ENR-06** Only `Published` courses accept enrollments.
- **ENR-07** An instructor can list students enrolled in their own courses.

### 3.4 Billing

- **BIL-01** A `Pending` enrollment creates an **invoice** for the course price.
- **BIL-02** A paid invoice is **immutable** (no changes to amount or lines).
- **BIL-03** A payment attempt can **succeed** or **fail**.
- **BIL-04** A payment that is still pending after **30 minutes** expires.
- **BIL-05** A refund is allowed only within **14 days** of payment.
- **BIL-06** A successful payment confirms the enrollment.
- **BIL-07** Payments go through an internal **fake payment gateway** (configurable to succeed/fail). No real provider.

### 3.5 Notifications

- **NTF-01** When an enrollment becomes `Confirmed`, a message is sent to the student.
- **NTF-02** Every sent message is stored in a **message log** (recipient, subject, body, sent time, related enrollment).
- **NTF-03** Sending uses a fake sender (no real email).
- **NTF-04** When an enrollment is **cancelled**, a message is sent to the student, saying why. *(Added 2026-12-02.)*
  - The student cancelled → "cancelled successfully".
  - A refund → **one** message: "your refund is complete" (no second message for the cancellation itself).
  - The payment was declined or expired (BIL-08) → "cancelled because the payment was declined / the time to pay ran out".

### 3.6 Billing ↔ Enrollment decisions (confirmed by the user on 2026-11-30)

- **BIL-08** When a payment **fails or expires** (BIL-03, BIL-04), the `Pending` enrollment is **cancelled**, and its seat goes to the first student on the waitlist (ENR-04).
- **BIL-09** A **refund** (BIL-05) **cancels** the enrollment, and its seat goes to the first student on the waitlist (ENR-04), like any other cancellation. *(Changed 2026-12-01: the earlier "the seat stays empty" rule was dropped.)*
- **BIL-10** When an enrollment is cancelled while its invoice is **unpaid**, the invoice is **cancelled** too.
- **BIL-11** A student promoted from the waitlist gets the **same 30-minute** payment window (BIL-04).
- **BIL-02 decision (2026-12-01):** there is **no** feature to change an invoice's amount. The amount is the course price when the invoice is created, and it never changes. So BIL-02 holds for every invoice, paid or not.

## 4. Design decisions

Applied in the build (2026-12-03). Change them with the user before changing the code.

- **Currency:** a single currency, `decimal(18,2)`, modeled as the `Money` value object (shared kernel).
- **Cross-module data:** a module keeps a **local copy** of the data it needs from another module, fed by integration events (e.g. Billing keeps course prices), instead of calling the other module synchronously. See `Domain.md` §4. Consequence: right after a course is published, enrolling may return `404 Enrollment.CourseNotAvailable` for about 1–2 seconds.
- **Declined payment:** recorded as a payment attempt; the invoice becomes `Failed` and the response is `200` with `status = "Failed"`, not an error (BIL-03).
