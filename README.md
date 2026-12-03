# EduVerse Backend (ASP.NET Core Web API)

The server part of EduVerse: login, courses, QR attendance, course materials, AI quiz/summary/assistant, and a dashboard per role. Flutter apps and web pages talk to it with JSON.

- Language/framework: C# on ASP.NET Core, .NET 8
- Database: **SQLite by default** (one file, `eduverse.db`). You do **not** need SQL Server or any database installed.

---

## Run it on Kali Linux (step by step)

Copy each command exactly. Lines starting with `#` are comments, do not type them.

### Step 1. Install the .NET 8 SDK

The SDK is the toolbox that builds and runs C# programs.

```bash
sudo apt update
sudo apt install -y curl ca-certificates libicu-dev
curl -L https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
chmod +x dotnet-install.sh
./dotnet-install.sh --channel 8.0
```

(Official installer from Microsoft: https://learn.microsoft.com/dotnet/core/install/linux-scripted-manual)

It installs into `~/.dotnet`. Tell your terminal where it is. Kali uses `zsh` by default, so use the first block. If you changed to bash, use the second.

```bash
# zsh (Kali default)
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.zshrc
echo 'export PATH=$PATH:$HOME/.dotnet:$HOME/.dotnet/tools' >> ~/.zshrc
source ~/.zshrc
```

```bash
# bash
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.bashrc
echo 'export PATH=$PATH:$HOME/.dotnet:$HOME/.dotnet/tools' >> ~/.bashrc
source ~/.bashrc
```

Check it worked:

```bash
dotnet --version
```

You should see a number starting with `8.`

### Step 2. Get the project files

Pick ONE way.

**A. You have `eduverse-setup.sh`** (it creates every file for you):

```bash
bash eduverse-setup.sh
```

**B. You have `eduverse-backend.zip`:**

```bash
sudo apt install -y unzip
unzip eduverse-backend.zip
```

Both give you a folder called `eduverse-backend`. Go into it:

```bash
cd eduverse-backend
```

### Step 3. Download the libraries (restore)

```bash
dotnet restore
```

This needs internet the first time. It downloads the packages the project uses (a "package" is a ready-made library).

### Step 4. Run the server

```bash
dotnet run
```

The first run builds the project, creates `eduverse.db` and fills it with demo data. When you see `Now listening on: http://localhost:5080` it is running. Leave this terminal open. Stop the server with `Ctrl+C`.

### Step 5. Open Swagger and log in

Swagger is a web page that lets you try every endpoint by clicking. Open in your browser:

**http://localhost:5080/swagger**

1. Click `POST /api/auth/login` -> **Try it out**.
2. Use this body and click **Execute**:
   ```json
   { "email": "admin@eduverse.local", "password": "Admin@123" }
   ```
3. Copy the long `token` value from the response.
4. Click the green **Authorize** button at the top, paste the token, click **Authorize**.
5. Now try `GET /api/dashboard/admin`.

### If something fails

| What you see | What to do |
|---|---|
| `dotnet: command not found` | Redo the PATH lines in Step 1, or open a new terminal. |
| `Couldn't find a valid ICU package` | `sudo apt install -y libicu-dev`, then run again. |
| `Unable to find package ...` / restore fails | Check your internet, then run `dotnet restore` again. |
| `Address already in use` | Another program uses port 5080. Run `dotnet run --urls http://localhost:5090` and open `:5090/swagger`. |
| `401 Unauthorized` in Swagger | You did not click **Authorize** with a fresh token, or it expired (8 hours). Log in again. |
| `403 Forbidden` | Your role is not allowed there (for example a student calling an instructor endpoint). Log in as the right user. |
| Want a clean start | Stop the server, delete `eduverse.db` and the `uploads` folder, run `dotnet run` again. |
| A build error with `error CS...` | Copy the whole error line and send it to your teammate or to me. |

---

## Demo accounts (created on first run)

| Role | Email | Password |
|---|---|---|
| Admin | admin@eduverse.local | Admin@123 |
| Instructor | sara@eduverse.local | Instructor@123 |
| Instructor | omar@eduverse.local | Instructor@123 |
| Student | mona@eduverse.local | Student@123 |
| Student | youssef@eduverse.local | Student@123 |
| Student | nour@eduverse.local | Student@123 |
| Student | karim@eduverse.local | Student@123 |

Demo data: 3 courses (CS101, CS230 by Dr. Sara; CS310 by Dr. Omar), enrollments, one finished attendance session with 2 check-ins, one **open** attendance session (id 2, open 7 days) for demoing check-in, and two sample text materials. Public sign-up (`POST /api/auth/register`) always creates a Student; admins create instructors with `POST /api/users`.

---

## The rotating QR code (attendance)

Goal: stop a student sending a screenshot of the QR code to a friend who is not in class.

1. The instructor starts a session: `POST /api/attendance/sessions`. The server creates a random **secret** for that session. The secret never leaves the server.
2. Every 5 seconds the code changes. The server computes it from three things:
   `token = HMAC-SHA256( secret, "sessionId:window" )` where `window = unix seconds / 5`.
   (HMAC is a one-way scrambling function: without the secret nobody can calculate or guess a valid code.)
3. The instructor's screen asks `GET /api/attendance/sessions/{id}/token` every second or two and redraws the QR with the token it gets (the answer also says when that token ends).
4. A student scans and sends `POST /api/attendance/checkin` with `sessionId` and `token`. The server accepts it only if the token matches the **current** 5-second window or the **one just before** (a small allowance for network delay). Anything older is rejected, so a shared screenshot is dead in about 10 seconds.
5. The server also rejects: students not enrolled in the course, a second check-in for the same session (also enforced by a database unique index), and sessions that ended.

The code with comments is in `Services/AttendanceTokenService.cs`.

---

## AI features (Gemini)

Endpoints: `POST /api/ai/quiz`, `POST /api/ai/summarize`, `POST /api/ai/ask`.

**They are OFF until you add a Gemini API key.** Without a key they answer **HTTP 503** with a clear message. The rest of the API works normally.

To turn them on:

1. Get a free key at https://aistudio.google.com/apikey
2. Open `appsettings.json` and replace `PASTE_YOUR_GEMINI_KEY_HERE` in the `Gemini` section with your key.
   (Or, without editing the file: `export Gemini__ApiKey="your-key"` before `dotnet run`.)
3. Restart the server.

The model name is the `Gemini:Model` setting (default `gemini-2.5-flash`). If Google retires that name and you get a 502 error mentioning the model, set another current model name from https://ai.google.dev/gemini-api/docs/models.

What the AI can read: `.txt`, `.md`, `.csv` and `.pdf` (up to 10 MB) materials. `.docx`, `.pptx` and images can be uploaded and downloaded but the AI skips them.

**Never share or upload your key.** Do not commit it to git.

---

## Endpoints

All need `Authorization: Bearer <token>` except register/login. Errors always look like `{ "status": 403, "title": "...", "detail": "..." }`.

| Area | Endpoint | Who |
|---|---|---|
| Auth | `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/auth/me` | public / any |
| Users | `GET /api/users`, `POST /api/users` | Admin (+Instructor can list students) / Admin |
| Courses | `GET /api/courses`, `GET /api/courses/{id}`, `POST /api/courses` | any / any / Admin, Instructor |
| | `GET /api/courses/catalog`, `POST /api/courses/{id}/enroll` | Student |
| | `GET/POST /api/courses/{id}/students`, `DELETE /api/courses/{id}/students/{studentId}` | Admin, course's Instructor |
| Attendance | `POST /api/attendance/sessions`, `GET /api/attendance/sessions/{id}/token`, `POST .../close` | Instructor (own course) |
| | `POST /api/attendance/checkin`, `GET /api/attendance/my` | Student |
| | `GET /api/attendance/sessions?courseId=`, `GET /api/attendance/sessions/{id}/records` | Admin, course's Instructor |
| Materials | `POST /api/courses/{id}/materials` (multipart: Title, File), `DELETE /api/materials/{id}` | Instructor (own course) |
| | `GET /api/courses/{id}/materials`, `GET /api/materials/{id}/download` | course's Instructor, Admin, enrolled Student |
| Quizzes | `GET /api/quizzes?courseId=`, `GET /api/quizzes/{id}`, `POST /api/quizzes/{id}/submit` | members / members (students get no answers) / Student |
| AI | `POST /api/ai/quiz` | Instructor |
| | `POST /api/ai/summarize` | course members |
| | `POST /api/ai/ask` | Student |
| Dashboards | `GET /api/dashboard/admin`, `/instructor`, `/student` | matching role |

`EduVerse.http` has a ready example for every flow (VS Code with the "REST Client" extension).

Upload limits and allowed file types are in the `Storage` section of `appsettings.json`. Files are saved in the `uploads` folder under random names.

---

## Switch to SQL Server (optional)

Only if your team has a SQL Server. In `appsettings.json`:

1. Set `"Database": { "Provider": "SqlServer" }`
2. Edit the `ConnectionStrings:SqlServer` text to point to your server.

Restart. The tables and demo data are created on first run. Nothing else changes. (Tables are created automatically with `EnsureCreated`; the project does not use EF migrations.)

---

## Before real use

- Change `Jwt:Key` in `appsettings.json` to your own long random text (32+ characters).
- Change the demo passwords.
- The API allows requests from any website (CORS open) to make Flutter/web development easy. Restrict it in `Program.cs` before publishing.

## Folders

```
Controllers/   the HTTP endpoints
DTOs/          the JSON shapes sent and received
Models/        database tables (C# classes)
Data/          database context + demo data
Services/      password hashing, JWT, QR token, Gemini, file storage
Properties/    run settings (port 5080)
```

## Appendix: Windows / macOS

- **Windows:** install the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0 , open PowerShell in the folder, then `dotnet restore` and `dotnet run`. To rebuild the folder from the script: `powershell -ExecutionPolicy Bypass -File eduverse-setup.ps1`.
- **macOS:** same installer page (choose macOS), then `bash eduverse-setup.sh`, `cd eduverse-backend`, `dotnet restore`, `dotnet run`.
- The Swagger address is the same: http://localhost:5080/swagger

## Web UI

The project now also serves a server-rendered website (Razor views + Bootstrap) next to
the API. Same app, same database, same run command.

### Run it

```bash
cd eduverse-backend
dotnet run
```

Then open **http://localhost:5080** and log in. The API and Swagger are untouched:
Swagger is still at **http://localhost:5080/swagger**.

### Demo logins

| Role       | Email               | Password      |
| ---------- | ------------------- | ------------- |
| Admin      | admin@eduverse.local | Admin@123    |
| Instructor | sara@eduverse.local  | Instructor@123 |
| Instructor | omar@eduverse.local  | Instructor@123 |
| Student    | mona@eduverse.local  | Student@123   |
| Student    | youssef@eduverse.local | Student@123 |

### Pages by role

- **Everyone**: `/Account/Login`, and `/` which redirects to the right dashboard for the
  logged-in role.
- **Admin**: dashboard numbers (`/Admin/Dashboard`), users list and create user
  (`/Admin/Users`), courses list and create course (`/Admin/Courses`).
- **Instructor**: my courses (`/Instructor/Courses`), course students, attendance
  sessions with the live rotating QR page (Attendance &rarr; Start session &rarr; Show QR),
  materials upload and list, quizzes list and the AI "Generate quiz" button.
- **Student**: browse courses and enroll (`/Student/Catalog`), my courses
  (`/Student/MyCourses`), materials list and download, attendance check-in
  (`/Student/CheckIn`), my attendance (`/Student/MyAttendance`), and the AI assistant
  (`/Student/Assistant`).

### How the QR demo works

1. Log in as an instructor (sara), open a course card, click **Attendance**, then
   **Start session & show QR**.
2. The page shows a QR code and its text token. Both change every 5 seconds, and the
   page also shows how many students have checked in so far.
3. In another browser (or a private window), log in as a student (mona), open
   **Attendance Check-in**, enter the session number and the current code.
4. The check-in appears on the QR page within a second.

The web pages use cookie login. The API keeps using JWT exactly as before, so the
mobile/Flutter app and Swagger do not change.
