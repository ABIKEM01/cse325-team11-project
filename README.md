# ServeTogether

ServeTogether is a Blazor web app where ward and stake leaders post service projects and members sign up for time slots. It replaces the paper sign-up sheet and the group-chat thread that follows it: leaders know how many people are coming, and members see in one place where they're serving and when.

CSE 325: .NET Software Development, BYU-Idaho · Team 11

- **Live app:** https://servetogether-team11.onrender.com/
- **Trello board:** https://trello.com/b/1RMCQ9qr/team-11-cse-325-project
- **Demo video:** https://www.youtube.com/watch?v=cgknw6IAvRg

## Team

| Member | Main contributions |
| --- | --- |
| Abiodun Babayode | Project foundation (data model, roles, seeding), leader project and slot management, roster, layout and navigation, deployment |
| Amando Evangelista Santos Filho | _fill in_ |
| Deborah Sarah Okon | Browse upcoming projects, project details, My Commitments |
| Steven Ricardo Savarin Suárez | One-click slot sign-up with server-side capacity and duplicate checks, cancel service |

## Features

- **Accounts:** register, log in and log out (ASP.NET Core Identity). Two roles: Leader and Member.
- **Browse projects:** upcoming projects with date, location and open spots. Past projects are hidden.
- **Sign up and cancel:** one click to claim a spot. The server refuses full slots and double sign-ups, even if two people click at the same moment.
- **My Commitments:** a member's upcoming sign-ups, soonest first, with Cancel on each.
- **Leader tools:** create, edit and delete projects; add and remove time slots with a helper limit; view and print the roster of who signed up for each slot.
- **Built for every screen:** responsive layout that works on phones, tablets and desktops, keyboard navigation and a skip link.

---

## User guide

### For members

1. **Create an account.** Click **Register** in the menu, enter your email and a password, then log in.
2. **Find a project.** Open **Projects**. Each card shows the date, place and how many spots are still open. Click **View Details**.
3. **Sign up.** On the details page, each time slot shows its open spots. Click **Sign up** on the one that fits. The slot now says "You're signed up".
   - A slot marked **Full** has no spots left.
   - If you're not logged in, the button says **Log in to sign up** and brings you back afterwards.
4. **See your commitments.** Open **My Commitments** to see every upcoming slot you've joined, with the date, time and place.
5. **Cancel.** If your plans change, click **Cancel** (on My Commitments or the project page) and confirm. Your spot opens up for someone else.

### For leaders

Leader accounts see a **Leader** section in the menu.

1. **Post a project.** Click **New Project**, fill in the title, date, location and description, then **Create project**. New projects can't be dated in the past.
2. **Add time slots.** You land on the edit page. Under **Add a time slot**, pick a start and end time and how many helpers you need, then **Add slot**. Repeat for each slot. Members can only sign up once a project has at least one slot.
3. **Edit or delete.** **Manage Projects** lists every project, past and upcoming. Use **Edit** to change details or slots, or **Delete** to remove a project. Deleting a project or a slot also removes its sign-ups, and the app warns you first if anyone has signed up.
4. **See who's coming.** Click **Roster** to see the volunteers for each slot. **Print roster** gives you a clean printable list.

> Changing a project's date moves all of its time slots to the new day.

---

## Developer guide

### Tech stack

- .NET 8, Blazor Web App (interactive server rendering)
- Entity Framework Core 8 with SQLite
- ASP.NET Core Identity with roles
- Bootstrap 5

### Run it locally

You need the **.NET 8 SDK** (`global.json` pins it) and the EF Core tool:

```
dotnet tool install --global dotnet-ef --version 8.0.*
```

Then:

```
git clone https://github.com/ABIKEM01/cse325-team11-project
cd cse325-team11-project/ServeTogether
dotnet user-secrets set "SeedLeader:Email" "leader@servetogether.test"
dotnet user-secrets set "SeedLeader:Password" "<a password with upper, lower, digit and symbol>"
dotnet run
```

On first run the app creates its SQLite database (`Data/app.db`), applies migrations, creates the Leader role, your leader account and one sample project. Register any other account to act as a Member. The database file is not committed; everyone gets their own local copy.

### Project structure

```
ServeTogether/
├── Components/
│   ├── Layout/          MainLayout (frame, footer) and NavMenu (role-based links)
│   ├── Pages/
│   │   ├── Home.razor
│   │   ├── MyCommitments.razor
│   │   ├── NotFound.razor
│   │   ├── Projects/    Index (browse) and Details (sign up / cancel)
│   │   └── Leader/      Projects (manage), ProjectEditor (create/edit + slots), Roster
│   └── Account/         Identity pages from the template
├── Data/                ApplicationDbContext, ApplicationUser, SeedData, Migrations
├── Models/              ServiceProject, Slot, SignUp, plus ProjectForm and SlotForm (form models)
├── Services/            SignUpService (member actions), ProjectService (leader actions)
└── Program.cs
```

### Data model

| Entity | Key fields | Relationships |
| --- | --- | --- |
| ApplicationUser | Email, roles | Identity user |
| ServiceProject | Title, Description, Location, Date | Created by one leader; has many Slots (cascade delete) |
| Slot | StartTime, EndTime, Capacity | Belongs to one project; has many SignUps (cascade delete) |
| SignUp | SignedUpAt | Links one user to one slot; unique per (slot, user) |

### Security and error handling

- Leader pages use `[Authorize(Roles = "Leader")]`; members who open those URLs are sent to Access Denied.
- Sign-up rules are checked on the server inside a SQLite write transaction, so two people can't take the last spot at once. A unique index is the final backstop against double sign-ups.
- Members can only cancel their own sign-ups (the service matches on the signed-in user's id).
- Forms use data annotations (`ProjectForm`, `SlotForm`) and the services re-check the same rules.
- Database errors are logged and shown to the user as a friendly message instead of crashing the page. Unknown URLs show a "Page not found" page.
- No secrets are in the repo: the seed leader's password comes from user secrets locally and environment variables in production.

### Team workflow

- Pull before you start: `git pull`
- One branch per Trello card, then a pull request that someone else reviews before it merges to `main`
- If you change a model, add a migration in the same pull request: `dotnet ef migrations add <Name>`

---

## Deployment

The app is deployed on **Render** as a Docker web service, using the `Dockerfile` in the repo root.

1. Sign in at https://render.com with GitHub.
2. **New → Web Service**, choose this repository. Render detects the Dockerfile.
3. Instance type: **Free**.
4. Under **Environment**, add:
   - `SeedLeader__Email` = the leader email for the demo
   - `SeedLeader__Password` = a strong password
5. **Create Web Service.** The first build takes a few minutes. The URL is shown at the top of the page.

Notes:

- The free tier sleeps after about 15 minutes without traffic, so the first visit afterwards takes 30–60 seconds to wake up.
- The SQLite file lives on the container's disk, so data resets when the service redeploys. The seed leader and sample project are recreated on every start, which is enough for a demo.
