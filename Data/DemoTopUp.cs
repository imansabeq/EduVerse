using System.Security.Cryptography;
using System.Text;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Data;

/// <summary>
/// Fills an already-seeded demo database with a lot more material: extra
/// instructors, ~90 students, 11 courses, enrollments, course files, past and
/// live attendance sessions with check-ins, quizzes with questions and some
/// attempts. Deterministic and safe to run more than once - it stops when the
/// DEMO101 course already exists.
/// </summary>
public static class DemoTopUp
{
    public const string MarkerCode = "DEMO101";

    public static async Task<string> RunAsync(AppDbContext db, PasswordService hasher, FileStorageService storage)
    {
        var rnd = new Random(20260101);
        var report = new StringBuilder();

        // ---------- instructors ----------
        var instructors = await db.Users.Where(u => u.Role == AppRoles.Instructor).ToListAsync();
        var sara = instructors.FirstOrDefault(u => u.Email == "sara@eduverse.local");
        var omar = instructors.FirstOrDefault(u => u.Email == "omar@eduverse.local");
        if (sara == null)
        {
            sara = new User { FullName = "Dr. Sara Hassan", Email = "sara@eduverse.local", PasswordHash = hasher.Hash(DbSeeder.InstructorPassword), Role = AppRoles.Instructor };
            db.Users.Add(sara);
        }
        if (omar == null)
        {
            omar = new User { FullName = "Dr. Omar Khalil", Email = "omar@eduverse.local", PasswordHash = hasher.Hash(DbSeeder.InstructorPassword), Role = AppRoles.Instructor };
            db.Users.Add(omar);
        }
        await db.SaveChangesAsync();

        var extraTeachers = new[]
        {
            ("Dr. Hala Mansour", "hala@eduverse.local"),
            ("Dr. Tarek Nabil", "tarek@eduverse.local"),
            ("Dr. Yasmin Adel", "yasmin@eduverse.local"),
            ("Dr. Mona Farouk", "mona.farouk@eduverse.local"),
            ("Dr. Khaled Nabil", "khaled.nabil@eduverse.local"),
            ("Dr. Rania Saad", "rania.saad@eduverse.local"),
            ("Dr. Youssef Amin", "youssef.amin@eduverse.local"),
            ("Dr. Dina Kamal", "dina.kamal@eduverse.local"),
            ("Dr. Hassan Adel", "hassan.adel@eduverse.local"),
            ("Dr. Nourhan Fouad", "nourhan.fouad@eduverse.local"),
            ("Dr. Sherif Mansour", "sherif.mansour@eduverse.local"),
            ("Dr. Laila Hosny", "laila.hosny@eduverse.local"),
            ("Dr. Amr Ramadan", "amr.ramadan@eduverse.local"),
            ("Dr. Salma Ezzat", "salma.ezzat@eduverse.local"),
            ("Dr. Karim Shawky", "karim.shawky@eduverse.local"),
            ("Dr. Heba Sabry", "heba.sabry@eduverse.local"),
        };
        var teachers = new List<User> { sara, omar };
        foreach (var (name, email) in extraTeachers)
        {
            var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (existing == null)
            {
                existing = new User { FullName = name, Email = email, PasswordHash = hasher.Hash(DbSeeder.InstructorPassword), Role = AppRoles.Instructor };
                db.Users.Add(existing);
                await db.SaveChangesAsync();
            }
            teachers.Add(existing);
        }

        // ---------- written course text (always applied, old and new courses) ----------
        var described = await FillCourseTextsAsync(db);
        report.AppendLine($"instructors: {teachers.Count}");

        if (await db.Courses.AnyAsync(c => c.Code == MarkerCode))
        {
            report.AppendLine($"course descriptions written: {described}");
            report.AppendLine("The big demo set (students, DEMO courses, sessions, quizzes) is already there - nothing more to add there.");
            return report.ToString().TrimEnd();
        }

        // ---------- 90 students ----------
        var first = new[]
        {
            "Ahmed","Mona","Youssef","Nour","Karim","Salma","Omar","Habiba","Ali","Dina","Hassan","Mariam",
            "Mostafa","Aya","Khaled","Rana","Tamer","Hana","Sherif","Nada","Mahmoud","Farida","Amr","Yara",
            "Hesham","Menna","Adel","Doaa","Ramy","Shaimaa"
        };
        var last = new[]
        {
            "Ahmed","Ali","Hassan","Ibrahim","Mostafa","Sherif","Fahmy","Kamal","Nabil","Adel","Sami","Rashad",
            "Fouad","Zaki","Helal","Sabry","Tawfik","Ghoneim","Mansour","Salem"
        };
        var studentHash = hasher.Hash(DbSeeder.StudentPassword);
        var students = new List<User>();
        var seenNames = new HashSet<string>();
        for (var i = 1; i <= 90; i++)
        {
            var email = $"student{i:00}@eduverse.local";
            var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (existing != null)
            {
                students.Add(existing);
                continue;
            }
            string name;
            var guard = 0;
            do
            {
                name = $"{first[rnd.Next(first.Length)]} {last[rnd.Next(last.Length)]}";
                guard++;
            } while (!seenNames.Add(name) && guard < 50);
            var u = new User { FullName = name, Email = email, PasswordHash = studentHash, Role = AppRoles.Student };
            db.Users.Add(u);
            students.Add(u);
        }
        await db.SaveChangesAsync();
        report.AppendLine($"students: {students.Count}");

        // ---------- 11 courses ----------
        var courseSpecs = new (string Code, string Title, string Description)[]
        {
            ("DEMO101", "Web Development Fundamentals", "HTML, CSS, layout and the browser dev tools."),
            ("DEMO102", "Algorithms and Complexity", "Sorting, searching, big-O and recursion with worked examples."),
            ("DEMO103", "Operating Systems", "Processes, threads, memory management and scheduling."),
            ("DEMO104", "Software Engineering", "Requirements, design, testing and team practices behind shipping software."),
            ("DEMO105", "Machine Learning Basics", "Supervised learning, model evaluation and a first end-to-end project."),
            ("DEMO106", "Cybersecurity Fundamentals", "Threat models, authentication, web vulnerabilities and defence."),
            ("DEMO107", "Mobile App Development", "Building and shipping a mobile app from first screen to release."),
            ("DEMO108", "Data Visualisation", "Turning tables into charts people can actually read."),
            ("DEMO109", "Discrete Mathematics", "Logic, sets, graphs and proof techniques."),
            ("DEMO110", "Cloud and DevOps", "Containers, pipelines, deployment and monitoring."),
            ("DEMO111", "Human Computer Interaction", "Usability, accessibility and interface testing."),
        };

        var courses = new List<Course>();
        for (var i = 0; i < courseSpecs.Length; i++)
        {
            var spec = courseSpecs[i];
            var existing = await db.Courses.FirstOrDefaultAsync(c => c.Code == spec.Code);
            if (existing == null)
            {
                existing = new Course
                {
                    Code = spec.Code,
                    Title = spec.Title,
                    Description = spec.Description,
                    InstructorId = teachers[i % teachers.Count].Id,
                };
                db.Courses.Add(existing);
                await db.SaveChangesAsync();
            }
            courses.Add(existing);
        }
        report.AppendLine($"courses: {courses.Count}");

        // ---------- enrollments: every student in 3-5 courses ----------
        var enrolled = 0;
        foreach (var s in students)
        {
            var take = rnd.Next(3, 6);
            var picks = courses.OrderBy(_ => rnd.Next()).Take(take).ToList();
            foreach (var c in picks)
            {
                if (await db.Enrollments.AnyAsync(e => e.CourseId == c.Id && e.StudentId == s.Id)) continue;
                db.Enrollments.Add(new Enrollment
                {
                    CourseId = c.Id,
                    StudentId = s.Id,
                    EnrolledAt = DateTime.UtcNow.AddDays(-rnd.Next(10, 90)),
                });
                enrolled++;
            }
        }
        await db.SaveChangesAsync();
        report.AppendLine($"enrollments: {enrolled}");

        // ---------- course files ----------
        var materialTitles = new (string Title, string Ext, string Body)[]
        {
            ("Lecture notes", ".md", "# Lecture notes\n\nKey ideas from this week, with worked examples and a short summary at the end.\n"),
            ("Lab sheet", ".txt", "Lab sheet\n\n1. Read the task.\n2. Work through the exercises.\n3. Submit your answers before the deadline.\n"),
            ("Slides", ".md", "# Slides\n\n- Topic one\n- Topic two\n- What to read next\n"),
            ("Reading list", ".txt", "Reading list\n\n- Chapter 1\n- Chapter 2\n- One article from the course page\n"),
            ("Past exam", ".txt", "Past exam paper\n\nAnswer all questions. Time allowed: 90 minutes.\n"),
        };
        var materials = 0;
        foreach (var c in courses)
        {
            var count = rnd.Next(4, 7);
            for (var i = 0; i < count; i++)
            {
                var t = materialTitles[(i + c.Id) % materialTitles.Length];
                var storedName = Guid.NewGuid().ToString("N") + t.Ext;
                var path = Path.Combine(storage.Root, storedName);
                await File.WriteAllTextAsync(path, $"# {c.Code} - {c.Title}\n\n{t.Body}");
                db.Materials.Add(new Material
                {
                    CourseId = c.Id,
                    Title = $"{c.Code} - {t.Title} {i + 1}",
                    FilePath = storedName,
                    OriginalFileName = $"{c.Code.ToLowerInvariant()}-{t.Title.Replace(' ', '-').ToLowerInvariant()}{t.Ext}",
                    ContentType = t.Ext == ".md" ? "text/markdown" : "text/plain",
                    SizeBytes = new FileInfo(path).Length,
                    UploadedById = c.InstructorId,
                    UploadedAt = DateTime.UtcNow.AddDays(-rnd.Next(1, 60)),
                });
                materials++;
            }
        }
        await db.SaveChangesAsync();
        report.AppendLine($"materials: {materials}");

        // ---------- attendance sessions + check-ins ----------
        var sessions = 0;
        var checkins = 0;
        foreach (var c in courses)
        {
            var roster = await db.Enrollments.Where(e => e.CourseId == c.Id).Select(e => e.StudentId).ToListAsync();
            for (var w = 6; w >= 1; w--)
            {
                var start = DateTime.UtcNow.Date.AddDays(-7 * w).AddHours(9 + rnd.Next(0, 6));
                var s = new AttendanceSession
                {
                    CourseId = c.Id,
                    InstructorId = c.InstructorId,
                    StartsAt = start,
                    ExpiresAt = start.AddMinutes(90),
                    Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                };
                db.AttendanceSessions.Add(s);
                await db.SaveChangesAsync();
                sessions++;
                foreach (var sid in roster.Where(_ => rnd.NextDouble() < 0.78))
                {
                    db.AttendanceRecords.Add(new AttendanceRecord
                    {
                        SessionId = s.Id,
                        StudentId = sid,
                        MarkedAt = start.AddMinutes(rnd.Next(1, 40)),
                    });
                    checkins++;
                }
            }
            // one live session per course so check-in can be demoed right away
            var liveStart = DateTime.UtcNow.AddMinutes(-10);
            var live = new AttendanceSession
            {
                CourseId = c.Id,
                InstructorId = c.InstructorId,
                StartsAt = liveStart,
                ExpiresAt = liveStart.AddDays(7),
                Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            };
            db.AttendanceSessions.Add(live);
            await db.SaveChangesAsync();
            sessions++;
            foreach (var sid in roster.Where(_ => rnd.NextDouble() < 0.35))
            {
                db.AttendanceRecords.Add(new AttendanceRecord { SessionId = live.Id, StudentId = sid, MarkedAt = DateTime.UtcNow });
                checkins++;
            }
        }
        await db.SaveChangesAsync();
        report.AppendLine($"attendance sessions: {sessions}, check-ins: {checkins}");

        // ---------- quizzes ----------
        var questionBank = new (string Q, string[] Options, int Correct)[]
        {
            ("Which structure stores key/value pairs?", new[] { "A list", "A dictionary", "A queue", "A stack" }, 1),
            ("What does O(n log n) usually describe?", new[] { "A sort", "A lookup", "A copy", "A hash" }, 0),
            ("Which one is a relational database?", new[] { "SQLite", "Redis", "Kafka", "Nginx" }, 0),
            ("What does HTTP 404 mean?", new[] { "Server error", "Not found", "Forbidden", "Redirect" }, 1),
            ("Which layer does TCP belong to?", new[] { "Application", "Transport", "Network", "Link" }, 1),
            ("What is a unit test for?", new[] { "One small piece of code", "The whole system", "The database only", "The UI only" }, 0),
            ("What does a hash function do?", new[] { "Encrypts data", "Maps data to a fixed size value", "Compresses files", "Sorts data" }, 1),
            ("Which is a supervised learning task?", new[] { "Clustering", "Classification", "Compression", "Indexing" }, 1),
        };
        var quizzes = 0;
        var attempts = 0;
        foreach (var c in courses)
        {
            var roster = await db.Enrollments.Where(e => e.CourseId == c.Id).Select(e => e.StudentId).ToListAsync();
            for (var qi = 0; qi < 2; qi++)
            {
                var quiz = new Quiz
                {
                    CourseId = c.Id,
                    CreatedById = c.InstructorId,
                    Title = qi == 0 ? $"{c.Code} - Check your understanding" : $"{c.Code} - Midterm practice",
                    CreatedAt = DateTime.UtcNow.AddDays(-rnd.Next(3, 40)),
                };
                db.Quizzes.Add(quiz);
                await db.SaveChangesAsync();
                quizzes++;
                for (var q = 0; q < 4; q++)
                {
                    var bank = questionBank[(qi * 4 + q + c.Id) % questionBank.Length];
                    var question = new Question { QuizId = quiz.Id, Text = bank.Q };
                    db.Questions.Add(question);
                    await db.SaveChangesAsync();
                    for (var o = 0; o < bank.Options.Length; o++)
                    {
                        db.QuestionOptions.Add(new QuestionOption
                        {
                            QuestionId = question.Id,
                            Text = bank.Options[o],
                            IsCorrect = o == bank.Correct,
                        });
                    }
                    await db.SaveChangesAsync();
                }
                foreach (var sid in roster.Where(_ => rnd.NextDouble() < 0.45))
                {
                    db.QuizAttempts.Add(new QuizAttempt
                    {
                        QuizId = quiz.Id,
                        StudentId = sid,
                        Score = rnd.Next(1, 5),
                        Total = 4,
                        SubmittedAt = DateTime.UtcNow.AddDays(-rnd.Next(1, 20)),
                    });
                    attempts++;
                }
            }
        }
        await db.SaveChangesAsync();
        report.AppendLine($"quizzes: {quizzes}, attempts: {attempts}");

        described += await FillCourseTextsAsync(db);
        report.AppendLine($"course descriptions written: {described}");

        return report.ToString().TrimEnd();
    }

    /// <summary>Written course text: what the course is, what you will learn and the outline.</summary>
    private static readonly Dictionary<string, string> CourseTexts = new()
    {
            ["CS101"] = """
About this course
A first course in programming, in C#. You write real programs from the first week: variables, decisions, loops, methods and simple classes, and you learn to read the errors the compiler gives you.

What you will learn
- read and write small C# programs with confidence
- break a problem into steps and turn those steps into code
- use loops, methods and arrays for repeatable work
- debug your own code and read compiler errors calmly

Course outline
1. Your first program: input and output
2. Variables, types and operators
3. Decisions and loops
4. Methods and parameters
5. Arrays and lists
6. Files and simple error handling
7. Project: a console grade book
""",
            ["CS210"] = """
About this course
How data is organised, and how fast the usual operations are. Lists, stacks, queues, trees, hash tables, sorting and searching, with Big-O reasoning behind every choice.

What you will learn
- choose the right structure for a job and say why
- estimate the running time of a piece of code
- implement linked lists, stacks, queues and trees
- sort and search data efficiently

Course outline
1. Complexity and Big-O
2. Arrays and linked lists
3. Stacks and queues
4. Hashing and hash tables
5. Trees and heaps
6. Sorting algorithms
7. Graphs and traversal
8. Practice exam-style problems
""",
            ["CS230"] = """
About this course
Relational databases from the inside: modelling, normalisation, SQL, indexes and transactions, with hands-on work in SQLite and SQL Server.

What you will learn
- design a normalised schema from a description
- write SELECT, JOIN and GROUP BY queries with confidence
- use indexes and transactions sensibly
- explain ACID and what a transaction protects you from

Course outline
1. Data modelling and ER diagrams
2. Normalisation to 3NF
3. SQL basics
4. Joins and aggregates
5. Indexes and query plans
6. Transactions and concurrency
7. Building a small schema with EF Core
""",
            ["CS310"] = """
About this course
How packets get from one machine to another: TCP/IP, Ethernet, addressing, routing, DNS and HTTP, plus the tools used to look at real traffic.

What you will learn
- explain the layered network model
- read IP addressing and do simple subnetting
- capture and read traffic in Wireshark
- describe what happens, step by step, when you open a web page

Course outline
1. Layers and the OSI / TCP-IP models
2. Ethernet and switching
3. IP addressing and subnetting
4. Routing
5. TCP and UDP
6. DNS and HTTP
7. Wireshark lab
8. Network security basics
""",
            ["CS320"] = """
About this course
What the operating system does for your programs: processes, threads, scheduling, memory, files and permissions, with Linux examples throughout.

What you will learn
- explain how processes and threads live and die
- reason about scheduling and deadlock
- describe virtual memory and paging
- use Linux tools to inspect processes and files

Course outline
1. What an operating system does
2. Processes and threads
3. Scheduling
4. Synchronisation and deadlock
5. Memory and paging
6. File systems
7. Permissions and the shell
8. Linux lab
""",
            ["CS330"] = """
About this course
How real software gets built in a team: requirements, design, testing, version control and delivery, with the habits that keep a codebase healthy.

What you will learn
- write clear, testable requirements
- choose and justify a design
- write tests that catch regressions
- work with Git branches and pull requests
- review code constructively

Course outline
1. The software lifecycle
2. Requirements and user stories
3. Design and architecture
4. Testing and quality
5. Git and code review
6. Estimation and planning
7. Documentation
8. Team project
""",
            ["CS340"] = """
About this course
A practical first look at learning from data: features, training and testing, the main model families, and how to tell whether a model is actually any good.

What you will learn
- prepare a dataset for training
- train and evaluate simple models
- read accuracy, precision and recall correctly
- spot overfitting before it embarrasses you
- explain what a model can and cannot do

Course outline
1. What learning from data means
2. Cleaning data and building features
3. Linear and logistic regression
4. Decision trees and k-nearest neighbours
5. Overfitting and cross-validation
6. Metrics that matter
7. A small end-to-end project
""",
            ["CS350"] = """
About this course
Building a server-rendered web application with ASP.NET Core: routing, controllers, Razor views, forms, authentication and a database behind it.

What you will learn
- build pages with MVC and Razor
- handle forms and validation properly
- add login and role-based access
- talk to a database with EF Core

Course outline
1. How the web works
2. MVC and routing
3. Razor views and layouts
4. Forms and validation
5. Authentication and roles
6. EF Core and SQLite
7. Styling with Bootstrap
8. Deploying the app
""",
            ["CS360"] = """
About this course
The attacker's view of a normal web application: passwords, sessions, injection, cross-site scripting, and the everyday defences that stop them.

What you will learn
- explain the common web attacks in plain words
- spot unsafe input handling in code
- apply hashing, salting and HTTPS correctly
- write a basic threat model

Course outline
1. Thinking like an attacker
2. Passwords and hashing
3. Sessions and cookies
4. SQL injection
5. Cross-site scripting and CSRF
6. HTTPS and certificates
7. Threat modelling
8. Capture-the-flag practice
""",
            ["CS370"] = """
About this course
Building one app that runs on Android, iOS and desktop with Flutter: widgets, layout, state, navigation and calling a backend.

What you will learn
- build screens from widgets and layout
- manage state without a tangle
- navigate between screens
- call an HTTP API and handle the answer
- produce a release build

Course outline
1. Dart basics
2. Widgets and layout
3. Lists and forms
4. State management
5. Navigation
6. Talking to an API
7. Theming the app
8. Building for release
""",
            ["DEMO101"] = """
About this course
The basics of building pages for the web: HTML structure, CSS layout, and enough JavaScript to make a page respond to the person using it.

What you will learn
- write clean, semantic HTML
- lay out pages with flexbox and grid
- style a page with one consistent palette
- add simple interactivity without a framework

Course outline
1. HTML structure
2. Text, links and images
3. CSS selectors and the box model
4. Flexbox
5. Grid
6. Responsive design
7. JavaScript basics
8. A small site project
""",
            ["DEMO102"] = """
About this course
How to measure and improve the cost of an algorithm, and the standard techniques that solve most of the problems you will meet.

What you will learn
- analyse time and space cost
- use divide and conquer, greedy and dynamic programming
- recognise when a problem is genuinely hard
- pick the right approach instead of guessing

Course outline
1. Measuring cost
2. Recursion and recurrence relations
3. Divide and conquer
4. Greedy algorithms
5. Dynamic programming
6. Graph algorithms
7. Complexity classes
8. Practice problems
""",
            ["DEMO103"] = """
About this course
Processes, memory and files seen from the inside, with short labs on Linux so the ideas stay concrete.

What you will learn
- describe how a process is created and scheduled
- explain paging and swapping
- use the shell to inspect processes and files
- reason about permissions

Course outline
1. Processes
2. Threads
3. Scheduling
4. Memory
5. File systems
6. Permissions
7. Shell lab
""",
            ["DEMO104"] = """
About this course
Working on software in a team without breaking each other's work: process, requirements, tests and reviews.

What you will learn
- choose a process that fits the project
- write requirements that can be tested
- review code so it improves
- keep a repository clean and reviewable

Course outline
1. Process models
2. Requirements
3. Design
4. Testing
5. Version control
6. Code review
7. Team project
""",
            ["DEMO105"] = """
About this course
A gentle, practical introduction to learning from data with small models and honest evaluation.

What you will learn
- clean and prepare data
- train simple models
- evaluate with the right metric
- explain the results to someone else

Course outline
1. Data and features
2. Regression
3. Classification
4. Overfitting
5. Evaluation
6. Project
""",
            ["DEMO106"] = """
About this course
The everyday security habits that protect a web application, explained through the attacks they stop.

What you will learn
- hash passwords properly
- avoid injection and cross-site scripting
- use HTTPS end to end
- build a simple threat model

Course outline
1. Attack surfaces
2. Passwords
3. Injection
4. XSS and CSRF
5. Transport security
6. Threat modelling
7. Lab
""",
            ["DEMO107"] = """
About this course
Building a cross-platform app: screens, state, navigation and a live API, using Flutter and Dart.

What you will learn
- lay out screens that work at any size
- manage state as the app grows
- call an API and show the data
- build and run the app on a phone

Course outline
1. Dart
2. Widgets
3. Layout
4. State
5. Navigation
6. HTTP
7. Release build
""",
            ["DEMO108"] = """
About this course
Turning tables into charts people can read: choosing the right chart, honest scales, colour, and telling a story with data.

What you will learn
- pick the right chart for the question
- design readable axes and legends
- avoid misleading scales and colours
- build charts from real data

Course outline
1. Questions before charts
2. Chart types
3. Scales and axes
4. Colour and accessibility
5. Dashboards
6. Storytelling with data
7. Project
""",
            ["DEMO109"] = """
About this course
The mathematics behind computing: logic, sets, relations, counting, graphs and proof, with examples drawn from programs.

What you will learn
- write and read short proofs
- reason with sets and relations
- count combinations correctly
- use graphs to model problems

Course outline
1. Logic
2. Proof techniques
3. Sets and functions
4. Relations
5. Counting
6. Graphs
7. Number theory basics
""",
            ["DEMO110"] = """
About this course
Getting software from a laptop to a server safely and repeatably: containers, pipelines, configuration and monitoring.

What you will learn
- containerise an application
- write a CI pipeline that builds and tests
- manage configuration and secrets
- read logs and metrics when something breaks

Course outline
1. Cloud basics
2. Containers
3. Images and registries
4. CI and CD
5. Configuration and secrets
6. Monitoring
7. Deployment lab
""",
            ["DEMO111"] = """
About this course
Designing interfaces people can actually use: research, wireframes, usability testing and accessibility.

What you will learn
- run a small user study
- sketch wireframes quickly
- test a design with real people
- check a screen for accessibility

Course outline
1. Users and tasks
2. Research methods
3. Wireframing
4. Prototyping
5. Usability testing
6. Accessibility
7. Design project
""",
    };

    /// <summary>
    /// Writes the "About / What you will learn / Course outline" text into every course
    /// whose description is still a one-liner, old courses included. A description that
    /// already has real text in it (200 characters or more) is left alone.
    /// </summary>
    private static async Task<int> FillCourseTextsAsync(AppDbContext db)
    {
        var courses = await db.Courses.ToListAsync();
        var written = 0;
        foreach (var course in courses)
        {
            if ((course.Description ?? "").Trim().Length >= 200) continue;
            if (!CourseTexts.TryGetValue(course.Code, out var text)) continue;
            course.Description = text.Trim();
            written++;
        }
        if (written > 0) await db.SaveChangesAsync();
        return written;
    }

}
