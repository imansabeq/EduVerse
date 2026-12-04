# EduVerse Mobile

Flutter client for the EduVerse backend (the .NET 8 API you already run).
One app for all three roles: Admin, Instructor and Student. It talks to the
JSON API under `/api` with a JWT, exactly like the web app does.

> The backend MUST be running, or nothing in the app works.

## 1. Start the backend

```bash
cd ~/Downloads/eduverse-backend
dotnet run
```

That serves `http://localhost:5080`. This is enough for the Android emulator,
the Linux desktop app and Chrome.

For a **real phone** on the same Wi-Fi, the backend must listen on your
network, not only on localhost:

```bash
dotnet run --urls http://0.0.0.0:5080
```

Find your computer's IP with `hostname -I` (example: `192.168.1.20`).

## 2. Run the app

```bash
cd ~/Downloads/eduverse-mobile
flutter run -d linux        # desktop window, best choice on Kali (full features)
flutter run -d chrome       # browser (a few admin/report actions are unavailable, see below)
flutter run                 # Android emulator or a USB-connected phone
```

`flutter devices` lists what is available.

### Which backend address does the app use?

There is exactly one place for it: **`lib/config.dart`**.

| Where you run the app    | Address                              |
|--------------------------|--------------------------------------|
| Android emulator         | `http://10.0.2.2:5080` (default)     |
| Linux desktop / Chrome   | `http://localhost:5080`              |
| Real phone (same Wi-Fi)  | `http://<your-LAN-IP>:5080`          |

You do not have to edit the file: on the login screen tap the gear icon
(top right), type the address and Save. It is remembered. You can also start
the app with `flutter run -d linux --dart-define=API_BASE_URL=http://localhost:5080`.

When running on the Linux desktop or Chrome, set the address to
`http://localhost:5080` once (gear icon), because the built-in default is the
Android emulator address.

## 3. Demo accounts (from the backend seed data)

| Role       | Email                    | Password        |
|------------|--------------------------|-----------------|
| Admin      | admin@eduverse.local     | Admin@123       |
| Instructor | sara@eduverse.local      | Instructor@123  |
| Instructor | omar@eduverse.local      | Instructor@123  |
| Student    | mona@eduverse.local      | Student@123     |
| Student    | youssef@eduverse.local   | Student@123     |
| Student    | nour@eduverse.local      | Student@123     |
| Student    | karim@eduverse.local     | Student@123     |

There is no sign-up screen on purpose: only the admin creates users.

## 4. What is in the app

**Everyone:** login, role dashboard, profile (edit name, email, password), logout.

**Admin:** users (search, filter by role, create, edit, reset password, delete),
courses (search, create, edit, delete).

**Instructor:** my courses, then per course: students (add, remove), attendance
(start a session, live rotating QR, close, who checked in), materials (upload,
download, summarize with AI, delete), quizzes (generate with AI, view
questions with correct answers, results per quiz), course report.

**Student:** course catalog and enroll, my courses, materials (download,
summarize with AI), quizzes (take once, see the score), attendance check-in,
my attendance history, AI assistant chat per course.

### Live QR (instructor)

The QR shows `sessionId:code`. The code changes every 5 seconds. The app asks
the server for the current code every second and redraws the QR the moment it
changes, so the screen is never behind. Students scan it with the Android app, or type the Session ID and the
code in the check-in screen. Pasting the whole `sessionId:code`
text into the code box also works.

## 5. Differences from the web app

* **CSV export is web-only.** On mobile the same data is shown as cards.
* The UI is in English, like the web UI.
* **Camera QR scanning works on Android (and iOS) only.** The student check-in
  screen shows a "Scan QR code" button there. It opens the camera, reads the
  `sessionId:code` text and checks you in. On **Linux desktop and in Chrome the
  button is not shown**, because Flutter's camera plugin has no Linux desktop
  support and the browser build is not set up for it. There you type the
  Session ID and code, which is also available on Android. The app never calls
  the camera plugin on Linux. On Android, allow the camera permission when asked.
* **Creating a quiz by hand does not exist** in the backend (neither web nor API).
  Quizzes are made with the AI button.
* Edit and delete of users and courses, password reset, profile edit, quiz
  results and the course report are only offered by the backend's web pages,
  not by its JSON API. The app signs in to those pages the same way a browser
  does (using the password you typed at login, kept in memory only) and uses
  them. This works in the Android and Linux apps. It does **not** work in the
  Chrome build, where those screens show a message instead. If the app was
  restarted and the password is no longer in memory, it asks for it once.
* AI features need the Gemini key set in the backend's `appsettings.json`.
  Without it the app shows the backend's message ("AI features are turned off...").

## 6. Run the tests

```bash
cd ~/Downloads/eduverse-mobile
flutter analyze
flutter test
```

With the backend running (a fresh database with the demo data), the live tests
can also be run. They create and delete their own temporary data:

```bash
EDUVERSE_TEST_URL=http://localhost:5080 flutter test test/live_integration_test.dart
```

The "seeded quiz" part of that test expects at least one quiz in course CS101,
so create one with the AI button first, or skip that file.

## 7. Troubleshooting

| Problem | Fix |
|---------|-----|
| "Cannot reach the server at ..." | Backend not running, or wrong address. Gear icon on the login screen. On a real phone use `--urls http://0.0.0.0:5080` and allow port 5080 in the firewall. |
| `flutter: command not found` | Open a new terminal, or run `export PATH="$HOME/flutter/bin:$PATH"`. |
| `flutter run -d linux` says toolchain missing | `sudo apt install clang cmake ninja-build pkg-config libgtk-3-dev zenity` |
| Android emulator/phone not found | Install Android Studio (SDK + an emulator) or enable USB debugging, then `flutter doctor`. Linux desktop needs none of this. |
| "Your session expired" | The login token ran out (8 hours by default). Sign in again. |
| Upload says file type not allowed | The backend accepts pdf, txt, md, docx, pptx, png, jpg, jpeg up to 20 MB. |
| AI says it is turned off | Add `Gemini:ApiKey` to the backend `appsettings.json` and restart it. |
