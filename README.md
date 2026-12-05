# 🎓 EduVerse: Full-Stack Learning Management System with Rotating-QR Attendance & AI Study Tools

**JSON Web API (ASP.NET Core 8) · Server-Rendered Web UI (Razor + Bootstrap 5) · Flutter Mobile Client · EF Core · SQLite / SQL Server · JWT + Cookie Authentication · Google Gemini AI**

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-ASP.NET%20Core%208-239120?style=flat&logo=csharp&logoColor=white)
![EF Core](https://img.shields.io/badge/ORM-EF%20Core-512BD4?style=flat)
![Database](https://img.shields.io/badge/Database-SQLite%20%7C%20SQL%20Server-003B57?style=flat&logo=sqlite&logoColor=white)
![UI](https://img.shields.io/badge/UI-Razor%20%2B%20Bootstrap%205-0a8ca6?style=flat&logo=bootstrap&logoColor=white)
![Auth](https://img.shields.io/badge/Auth-JWT%20%2B%20Cookie-000000?style=flat&logo=jsonwebtokens&logoColor=white)
![Flutter](https://img.shields.io/badge/Mobile-Flutter%203-02569B?style=flat&logo=flutter&logoColor=white)
![AI](https://img.shields.io/badge/AI-Google%20Gemini-0a8ca6?style=flat&logo=googlegemini&logoColor=white)

EduVerse is a university graduation project: a complete learning platform where an **admin** runs the institution, **instructors** run their courses, and **students** attend, read, and get tested. It ships as **one ASP.NET Core application that serves two surfaces at once** — a JWT-secured JSON API for mobile clients and a server-rendered Razor website for the browser — over a single database and a single `dotnet run`. Around that core it adds a gradebook with letter grades, a student progress tracker, a yes/no course feedback survey, a lecture/exam/deadline calendar, and lecture locations (rooms) on attendance sessions.

Two pieces do the heavy lifting. **Attendance is a rotating QR code** whose token is recomputed every 5 seconds from a server-only secret, so a screenshot forwarded to an absent friend is dead before it can be used. **Course material becomes study material**: Google Gemini generates quizzes from a lecture file, summarizes it, and answers student questions grounded in the course's own documents.

---

## 📌 Table of Contents
- [Demo](#-demo)
- [Why This Project](#-why-this-project)
- [Feature Matrix](#-feature-matrix)
- [System Architecture](#-system-architecture)
- [The Rotating QR Code](#-the-rotating-qr-code)
- [AI Features (Gemini)](#-ai-features-gemini)
- [Tech Stack](#-tech-stack)
- [Data Model](#-data-model)
- [Project Structure](#-project-structure)
- [Quick Start](#-quick-start)
- [Demo Accounts](#-demo-accounts)
- [Web UI by Role](#-web-ui-by-role)
- [Mobile App (Flutter)](#-mobile-app-flutter)
- [API Endpoints](#-api-endpoints)
- [Roadmap](#-roadmap)
- [Team](#-team)
- [Author](#-author)

---

## 🎬 Demo

Two short screen recordings of the running system.

**Web app walkthrough (1:23)**: signing in as instructor and admin, uploading and downloading course material, generating a quiz from a lecture file with Gemini, and running a live attendance session with the rotating QR code.



https://github.com/user-attachments/assets/a1e9e019-9bc2-4607-ae75-0ff52d9a919c







**Mobile app walkthrough (1:02)**: the Flutter client on a phone screen: signing in, the course catalog and enrollment, asking the AI assistant about course material, and taking a practice quiz.



https://github.com/user-attachments/assets/668eeffd-0d18-4c3b-bf01-30a334741725



Also committed as mp4: [web](docs/eduverse-demo-web.mp4) and [mobile](docs/eduverse-demo-mobile.mp4).

---

## 🌍 Why This Project

Attendance in a lecture hall is still taken by calling names or passing a paper sheet, and it is trivially gamed: sign for a friend, send a photo of the sheet, walk in twenty minutes late. Course material is uploaded to a group chat and never read. Quizzes are written by hand, one question at a time, by a lecturer who already has forty other things to do.

EduVerse treats all three as one problem. A course is a container that holds its own students, its own files, its own attendance sessions and its own quizzes. Everything a student can see is scoped to a course they are actually enrolled in, everything an instructor can change is scoped to a course they actually own, and the admin is the only one who creates accounts at all.

---

## ✨ Feature Matrix

| Area | Admin | Instructor | Student |
|---|---|---|---|
| **Accounts** | Create, edit, delete, reset password, search | View students in own courses | Own profile page |
| **Courses** | Create, edit, delete, search, assign instructor | View own courses | Browse catalog, enroll |
| **Enrollment** | Add or remove a student from any course | Add or remove students from own course | Enroll |
| **Materials** | View and download | Upload, list, open, download, delete | List and download (enrolled only) |
| **Attendance** | View sessions and records per course | Start session (optional lecture location), show live QR, close session, see who checked in | Check in with the code, open sessions with their rooms, own attendance history |
| **Quizzes** | View | Generate with AI, view results and CSV | Take quiz, see own score |
| **Gradebook** | View | Add graded items, enter scores per student, see letter grades | See own grades per course |
| **Progress and reports** | Course report + CSV export | Course report, attendance CSV, quiz results CSV | Own progress tracker across courses |
| **Feedback survey** | View results | View results per course | Answer a 9-question yes/no survey per course, optionally anonymous |
| **Calendar** | View, add, delete events | Add and delete lectures, exams and deadlines for own courses | View own calendar, filter by type |
| **AI** | - | Generate quiz | Summarize material, ask the assistant |

Role enforcement is not a UI trick. Every API controller checks the caller's role **and** their relationship to the specific course being touched, through a single `CourseAccess` service.

---

## 🏗️ System Architecture

```text
                     ┌───────────────────────────────────────┐
                     │               Clients                 │
                     │   Browser (Razor UI)  ·  Flutter app  │
                     └───────────────────┬───────────────────┘
                                         │
   ┌─────────────────────────────────────┴─────────────────────────────────────┐
   │                        EduVerse.Api  ·  ASP.NET Core 8                     │
   │                                                                            │
   │   Controllers/                │   Controllers/Web/                         │
   │   ─────────────               │   ───────────────                          │
   │   JSON API under /api         │   Razor MVC pages                          │
   │   JWT bearer authentication   │   Cookie authentication                    │
   │   Swagger at /swagger         │   Bootstrap 5 + ViewModels                 │
   │                               │                                            │
   │   Services/                                                                │
   │   ─────────                                                                │
   │   PasswordService        ·  PBKDF2 password hashing                        │
   │   TokenService           ·  JWT issue & validate                           │
   │   AttendanceTokenService ·  HMAC-SHA256 rotating QR token                  │
   │   FileStorageService     ·  random-name storage in uploads/                │
   │   MaterialContentService ·  text extraction for AI context                 │
   │   CourseAccess           ·  role + ownership checks per course             │
   │   GeminiService          ·  quiz / summary / assistant                     │
   │   GradebookSetup · FeedbackSetup · CalendarSetup · LocationSetup           │
   │                          ·  create their tables in an existing database,   │
   │                             grade maths and demo data                      │
   │   UserNumbers            ·  the small per-role numbers shown in the UI     │
   └───────────────┬─────────────────────────────────────┬──────────────────────┘
                   │                                     │
              EF Core                                HTTPS
                   ▼                                     ▼
        ┌──────────────────────┐              ┌──────────────────────┐
        │  SQLite (default)    │              │  Google Gemini API   │
        │  eduverse.db         │              │  quiz · summary ·    │
        │  ── or ──            │              │  assistant           │
        │  SQL Server          │              └──────────────────────┘
        └──────────────────────┘
```

The two authentication schemes coexist deliberately. JWT stays the **default** scheme so `/api` and Swagger behave exactly as they always have, while only the web controllers opt into cookies with `[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]`. Adding the website did not change a single line of the API's contract.

---

## 🔐 The Rotating QR Code

**The problem.** A static QR code on a projector is a photo away from being shared with someone who is not in the room.

**The design.** No token is ever stored. The server recomputes it on demand from a per-session secret:

```text
window = unix_time_seconds / 5
token  = HMAC-SHA256(key = session.secret, message = "sessionId:window")[0..6]   // 12 hex chars
```

- The **session secret is random, created with the session, and never leaves the server**, so no client can predict a future token or forge one.
- The instructor's page polls `GET /api/attendance/sessions/{id}/token` and redraws the QR; the response also says exactly when the current token dies.
- A check-in is accepted only if the token matches the **current** window **or the one immediately before it** — a deliberate tolerance for network delay, so a code scanned at 4.9 s is not rejected when the request lands at 5.1 s. Anything older is refused.
- Net effect: **a shared screenshot is useless within about ten seconds.**

Validation uses `CryptographicOperations.FixedTimeEquals`, so response timing does not leak how many characters of a guessed token were right. On top of that, the server rejects students who are not enrolled in the course, a second check-in for the same session (also backed by a database unique index), and sessions that have already ended.

The whole mechanism lives in one commented file: [`Services/AttendanceTokenService.cs`](Services/AttendanceTokenService.cs).

---

## 🤖 AI Features (Gemini)

| Endpoint | Who | What it does |
|---|---|---|
| `POST /api/ai/quiz` | Instructor (own course) | Generates questions from one material or the whole course and **saves the quiz** |
| `POST /api/ai/summarize` | Course members | Condenses one material into a study summary |
| `POST /api/ai/ask` | Enrolled student | Answers a question using the course's own materials as context |

The AI features are **off until a key is configured**. Without one, these three endpoints answer `503` with a clear message while the rest of the platform keeps working normally — a missing key degrades one feature instead of breaking the app.

The assistant can read `.txt`, `.md`, `.csv` and `.pdf` material up to 10 MB. Other file types can still be uploaded, downloaded and shared; the AI simply skips them.

> [!IMPORTANT]
> The Gemini key lives in `appsettings.json`, which is **excluded by `.gitignore`**. Never commit it, and rotate it if it is ever exposed.

---

## 🧱 Tech Stack

| Layer | Choice | Why |
|---|---|---|
| Language / runtime | C# 12 · .NET 8 | Single runtime for API and web |
| Web framework | ASP.NET Core MVC + Razor Views | Server-rendered pages, no separate frontend build |
| API docs | Swagger / OpenAPI | Every endpoint testable from the browser |
| ORM | Entity Framework Core | Code-first model, provider switch by config |
| Database | SQLite (default) · SQL Server (optional) | Clone and run with zero setup; graduate to SQL Server by changing one setting |
| Authentication | JWT bearer (API) + Cookie (web) | Mobile-ready API without compromising the site |
| Password storage | PBKDF2 with per-user salt | Never store a plaintext password |
| Styling | Bootstrap 5 | Fast, consistent, responsive UI |
| AI | Google Gemini | Quiz generation, summarization, grounded Q&A |
| File storage | Local `uploads/` with random names | Original filename kept in the database, not on disk |

---

## 🗄️ Data Model

```text
User ──┬──< Enrollment >──┬── Course ──< Material
       │                  │
       │                  ├──< AttendanceSession ──< AttendanceRecord >── User
       │                  │
       │                  └──< Quiz ──< Question ──< QuestionOption
       │                                    │
       └──< QuizAttempt ────────────────────┘
                          Course ──< GradeItem ──< GradeEntry >── User
                          Course ──< CourseSurvey >── User
                          Course ──< CourseEvent
```

| Entity | Purpose |
|---|---|
| `User` | One row per account; `Role` is `Admin`, `Instructor` or `Student` |
| `Course` | Title, code, description, owning instructor |
| `Enrollment` | Many-to-many between students and courses |
| `Material` | Uploaded file: stored path, original name, content type, size |
| `AttendanceSession` | An open/closed window with its own secret and expiry |
| `AttendanceRecord` | One check-in, unique per (session, student) |
| `Quiz` / `Question` / `QuestionOption` | Quiz attached to a course, optionally to one material |
| `QuizAttempt` | A student's submitted answers and score |
| `GradeItem` / `GradeEntry` | A graded piece of a course (title, max score) and one student's score on it |
| `CourseSurvey` | One student's yes/no answers for one course, with an anonymous flag; one per student per course |
| `CourseFeedback` | Older star-and-comment feedback table, kept so existing databases still fit; no longer shown |
| `CourseEvent` | A course calendar entry: lecture, exam or deadline, with time, place and notes |
| `AttendanceSession.Location` | Optional lecture location (room) stored on the session |

---

## 📁 Project Structure

```text
Controllers/           JSON API endpoints (/api)
Controllers/Web/       Razor MVC controllers (browser pages)
DTOs/                  Request and response shapes for the API
Models/Entities.cs     EF Core entities and the role constants
Data/                  DbContext + demo data seeder
Services/              Hashing, JWT, QR token, file storage, Gemini, access rules
ViewModels/            Shapes passed to Razor views
Views/                 Razor pages, grouped by area
wwwroot/               Static assets (site CSS)
Properties/            Launch settings (port 5080)
mobile/                Flutter client for Android, Linux desktop and web
EduVerse.http          Ready-made request for every flow (VS Code REST Client)
```

---

## 🚀 Quick Start

**Requirements:** .NET 8 SDK and nothing else. No database server needed.

```bash
git clone https://github.com/imansabeq/EduVerse.git
cd EduVerse
dotnet restore
dotnet run
```

The first run creates `eduverse.db` and seeds demo data. When the console prints `Now listening on: http://localhost:5080`:

- **Web UI** → http://localhost:5080
- **Swagger** → http://localhost:5080/swagger

### Configuration

`appsettings.json` is not in the repository (it holds secrets). Create it next to `EduVerse.Api.csproj`:

```json
{
  "Database": { "Provider": "Sqlite" },
  "ConnectionStrings": {
    "Sqlite": "Data Source=eduverse.db",
    "SqlServer": "Server=localhost;Database=EduVerse;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Jwt": {
    "Key": "replace-with-a-random-string-at-least-32-characters-long",
    "Issuer": "EduVerse",
    "Audience": "EduVerse"
  },
  "Gemini": {
    "ApiKey": "",
    "Model": "gemini-2.5-flash"
  }
}
```

To enable the AI features, put a key from https://aistudio.google.com/apikey into `Gemini:ApiKey` — or skip the file edit entirely:

```bash
export Gemini__ApiKey="your-key"
dotnet run
```

### Switching to SQL Server

Set `"Database": { "Provider": "SqlServer" }` and point `ConnectionStrings:SqlServer` at your server. Nothing else changes. Tables are created with `EnsureCreated`; the project does not use EF migrations.

### Common issues

| Symptom | Fix |
|---|---|
| `dotnet: command not found` | Install the .NET 8 SDK, or open a new terminal after adding it to `PATH` |
| `Couldn't find a valid ICU package` | `sudo apt install -y libicu-dev` |
| `Address already in use` | `dotnet run --urls http://localhost:5090` |
| `401 Unauthorized` in Swagger | Click **Authorize** with a fresh token (they expire after 8 hours) |
| `403 Forbidden` | The role is not allowed there — log in as the right user |
| AI endpoints return `503` | No Gemini key configured; everything else still works |
| Want a clean slate | Stop the server, delete `eduverse.db` and `uploads/`, run again |

---

## 👤 Demo Accounts

| Role | Email | Password |
|---|---|---|
| Admin | `admin@eduverse.local` | `Admin@123` |
| Instructor | `sara@eduverse.local` | `Instructor@123` |
| Instructor | `omar@eduverse.local` | `Instructor@123` |
| Student | `mona@eduverse.local` | `Student@123` |
| Student | `youssef@eduverse.local` | `Student@123` |
| Student | `nour@eduverse.local` | `Student@123` |
| Student | `karim@eduverse.local` | `Student@123` |

Seeded data on first run: three courses (CS101 and CS230 taught by Dr. Sara, CS310 by Dr. Omar), enrollments, one finished attendance session with check-ins, one **open** session for demoing the live QR, and sample materials.

A bigger demo set is available on request, from the project folder:

```bash
dotnet run -- --demo-topup       # more instructors, about 90 students, 11 demo courses, sessions, quizzes
dotnet run -- --gradebook-demo   # demo grade items and scores
dotnet run -- --feedback-demo    # demo survey answers
dotnet run -- --calendar-check   # demo calendar events
```

Each command prints a summary and exits. The top-up students are `student01@eduverse.local`, `student02@eduverse.local` and so on, all with `Student@123`; the extra instructors use `Instructor@123`.

> [!WARNING]
> These accounts are for local demos only. Change `Jwt:Key` and every demo password before exposing the app anywhere.

---

## 🖥️ Web UI by Role

| Role | Pages |
|---|---|
| **Everyone** | `/Account/Login` (with one-click demo account buttons) · `/` redirects to the dashboard for the signed-in role · `/Profile` · `/Calendar` · `/Gradebook/Course/{id}` · `/Feedback/Course/{id}` |
| **Admin** | Dashboard with institution-wide numbers · Users list, create, edit, delete, reset password, search · Courses list, create, edit, delete, search · Gradebook, feedback results, calendar and course report for any course |
| **Instructor** | My courses · Course students (add / remove) · Attendance sessions with optional location and the **live rotating QR** page · Materials (upload, open, download, delete) · Quizzes list and **AI generate** · Quiz results and CSV export · Gradebook · Feedback results · Course calendar · Course report and CSV export |
| **Student** | Course catalog and enroll · My courses · Materials list and download · Attendance check-in (shows open sessions with rooms) · My attendance · Quizzes and results · My grades · `/Progress` tracker · Feedback survey · Calendar · AI assistant |

### Demo the rotating QR in two windows

1. Sign in as `sara@eduverse.local`, open a course, go to **Attendance**, then **Start session & show QR**.
2. The code and its text token change every 5 seconds; the page also counts check-ins live.
3. In a private window, sign in as `mona@eduverse.local`, open **Attendance Check-in**, and enter the session number with the current code.
4. The check-in appears on the instructor's page within a second — and the code you copied a minute ago is already rejected.

---

## 📱 Mobile App (Flutter)

`mobile/` is a complete Flutter client for the same API: one app for all three roles, sharing the JWT authentication, the rotating-QR attendance and the Gemini features.

```bash
# terminal 1 - the backend must be running
dotnet run

# terminal 2 - the app
cd mobile
flutter run -d linux        # desktop window, the easiest target on Linux
flutter run -d chrome       # browser
flutter run                 # Android emulator or a USB-connected phone
```

### Backend address

There is one place for it, `mobile/lib/config.dart`, but you never have to edit it: tap the gear icon on the login screen and save. It is remembered.

| Where the app runs | Address |
|---|---|
| Android emulator | `http://10.0.2.2:5080` (default) |
| Linux desktop / Chrome | `http://localhost:5080` |
| Real phone on the same Wi-Fi | `http://<your-LAN-IP>:5080` |

For a real phone the backend has to listen on the network, not just localhost:

```bash
dotnet run --urls http://0.0.0.0:5080
```

`hostname -I` prints your machine's IP.

### What is in it

Sign in and profile for every role. **Admin:** dashboard, users and courses with search, create, edit, delete and password reset. **Instructor:** my courses, each with tabs for students, attendance (start a session with an optional location, live rotating QR, who checked in), materials upload, quizzes with AI generation and results, gradebook, feedback results and the course report; plus the calendar. **Student:** dashboard, catalog and enrollment, my courses with materials, quizzes, grades and feedback survey, check-in with open sessions and rooms, attendance history, progress tracker, calendar and the AI assistant.

### Differences from the web app

- **CSV export is web-only.** The same data is shown as cards on mobile.
- **Camera QR scanning works on Android only.** The scanner plugin has no Linux desktop support, so on desktop the button is hidden and you type the `sessionId:code`; pasting the whole text into the code box works too.
- **Hand-made quiz creation does not exist** in the backend; quizzes are generated with the AI button.
- A few actions have no JSON endpoint and are reached through the web pages by the app: user and course edit and delete, profile edit, quiz results and the course report. They work on Android and on Linux but **not in the Chrome build**.

### Tests

```bash
cd mobile
flutter analyze
flutter test
```

### Troubleshooting

| Problem | Fix |
|---|---|
| "Cannot reach the server" | Backend not running, or the wrong address. Gear icon on the login screen. |
| `flutter: command not found` | `export PATH="$HOME/flutter/bin:$PATH"`, or open a new terminal. |
| Linux toolchain missing | `sudo apt install clang cmake ninja-build pkg-config libgtk-3-dev zenity` |
| "Your session expired" | The JWT ran out (8 hours). Sign in again. |
| AI says it is turned off | Add `Gemini:ApiKey` to the backend's `appsettings.json` and restart. |

---

## 🔌 API Endpoints

All routes require `Authorization: Bearer <token>` except register and login. Errors are RFC 7807 problem details: `{ "status": 403, "title": "...", "detail": "..." }`.

| Area | Endpoint | Who |
|---|---|---|
| Auth | `POST /api/auth/register` · `POST /api/auth/login` · `GET /api/auth/me` | public / public / any |
| Users | `GET /api/users` · `POST /api/users` | Admin (instructors may list students) / Admin |
| Courses | `GET /api/courses` · `GET /api/courses/{id}` · `POST /api/courses` | any / any / Admin, Instructor |
| | `GET /api/courses/catalog` · `POST /api/courses/{id}/enroll` | Student |
| | `GET/POST /api/courses/{id}/students` · `DELETE /api/courses/{id}/students/{studentId}` | Admin, course instructor |
| Attendance | `POST /api/attendance/sessions` · `GET /api/attendance/sessions/{id}/token` · `POST .../close` | Instructor (own course) |
| | `POST /api/attendance/checkin` · `GET /api/attendance/my` | Student |
| | `GET /api/attendance/sessions?courseId=` · `GET /api/attendance/sessions/{id}/records` | Admin, course instructor |
| Materials | `POST /api/courses/{id}/materials` (multipart) · `DELETE /api/materials/{id}` | Instructor (own course) |
| | `GET /api/courses/{id}/materials` · `GET /api/materials/{id}/download` | Course members, Admin |
| Quizzes | `GET /api/quizzes?courseId=` · `GET /api/quizzes/{id}` · `POST /api/quizzes/{id}/submit` | Course members (students never receive the answer key) |
| AI | `POST /api/ai/quiz` · `POST /api/ai/summarize` · `POST /api/ai/ask` | Instructor / course members / Student |
| Dashboards | `GET /api/dashboard/admin` · `/instructor` · `/student` | Matching role |
| Rooms | `GET /api/rooms/open` · `GET /api/rooms/history` | Student |
| Gradebook | `GET /api/courses/{id}/grades` · `POST .../grades/items` · `DELETE .../grades/items/{itemId}` · `PUT .../grades/items/{itemId}/score` | Course members read; only the course instructor edits |
| Progress | `GET /api/progress` | Student |
| Feedback | `GET /api/courses/{id}/feedback` · `PUT` · `DELETE` | Course members read (results for the course instructor); `PUT` and `DELETE` are student-only |
| Calendar | `GET /api/calendar/my` · `GET /api/calendar/course/{id}` · `POST /api/calendar` · `DELETE /api/calendar/{id}` | any / any / Instructor, Admin / Instructor, Admin |

`EduVerse.http` contains a working request for every flow.

---

## 🗺️ Roadmap

- [x] JSON API with JWT auth, role-based access and Swagger
- [x] Rotating-QR attendance with server-side HMAC tokens
- [x] File materials with safe random-name storage
- [x] Quizzes, attempts, scoring and per-quiz results
- [x] Gemini quiz generation, summarization and grounded assistant
- [x] Server-rendered web UI covering all three roles, with CSV exports
- [x] **Flutter mobile client** for Android, Linux desktop and web
- [x] Gradebook with letter grades and a student progress tracker
- [x] Yes/no course feedback survey with an anonymous option
- [x] Course calendar for lectures, exams and deadlines
- [x] Lecture locations on attendance sessions
- [ ] SQL Server deployment for the university demo
- [ ] Notifications (email / push) for new materials, quizzes and attendance
- [ ] EF Core migrations to replace `EnsureCreated` for safe schema evolution

---

## 👥 Team

A graduation project for the **Software Technology** programme (B.Tech in ICT).

- Iman Sabeq
- Mostafa Asem
- Abdelrahman Muharram
- Haroon Mousa
- Yomna Mohamed 
- Motaz Abdelaziz 
- Menna shaaban
- Moamen Elgraihy

**Supervisors:** Dr. Eman Monier · Hanaa

---

## ⚖️ Before Real Use

- Replace `Jwt:Key` with your own long random value (32+ characters).
- Change every demo password and remove the seeded accounts.
- Restrict CORS in `Program.cs` — it is deliberately open now so a Flutter client can talk to the API during development.
- Keep `appsettings.json` out of version control, and rotate the Gemini key if it is ever exposed.

---

## 👤 Author

**Iman Sabeq** · [LinkedIn](https://www.linkedin.com/in/imansabeq)
