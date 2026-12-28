# Candidate Registration Portal

Candidates register through a public form. An administrator signs in to search, view, shortlist, select,
reject, delete and export the registrations, and to download ID cards. An activity log shows who did what.

- **UI:** Angular 22 with Angular Material (`candidate-portal-ui`)
- **API:** ASP.NET Core on .NET 10 (`backend/CandidateRegistration.API`)
- **Storage:** a CSV file, so no database server is needed

## Setup

You need the [.NET SDK](https://dotnet.microsoft.com/download) 10 or later and [Node.js](https://nodejs.org) 24.15 or later.

**1. Start the API:**

```
cd backend/CandidateRegistration.API
dotnet run --launch-profile http
```

It runs at http://localhost:5033, with API documentation at http://localhost:5033/swagger.

**2. Start the UI** in a second terminal:

```
cd candidate-portal-ui
npm install
npm start
```

Open http://localhost:4200. During development, sign in as `admin` with the password `Admin@1234`.

**Or start both at once** with `./run.sh` (on Windows, use Git Bash). Ctrl+C stops both.

### Changing the administrator password

The default password is public knowledge, so it works only in development (`appsettings.Development.json`). A server has
no password until you set `Admin__PasswordHash`. To use your own password, of at least 12 characters:

```
cd backend/CandidateRegistration.API
dotnet run -- set-admin-password
```

It saves a hash in your .NET user secrets, which replaces the default on this computer, and prints the value to use on a
server. Restart the API afterwards.

## Tests

```
cd backend/CandidateRegistration.API.Tests
dotnet test
```

```
cd candidate-portal-ui
npm test -- --watch=false
```

## API

| Endpoint | Access | Purpose |
|---|---|---|
| `POST /api/candidates` | Public | Register a candidate (`multipart/form-data`) |
| `POST /api/auth/login` | Public | Sign in and get an access token |
| `GET /api/candidates` | Administrator | List with `search`, `status`, `sponsorshipRequired`, `sortBy`, `sortDirection`, `page`, `pageSize` |
| `GET /api/candidates/{id}` | Administrator | Complete details |
| `GET /api/candidates/{id}/resume` | Administrator | Download the resume |
| `GET /api/candidates/{id}/photo` | Administrator | The photo, if there is one |
| `PUT /api/candidates/{id}/status` | Administrator | Set the status to `Shortlisted`, `Selected`, `Rejected` or `New` |
| `DELETE /api/candidates/{id}` | Administrator | Permanently delete a candidate, their resume and their photo |
| `GET /api/candidates/export` | Administrator | Download all candidates as CSV |
| `GET /api/candidates/statistics` | Administrator | Dashboard totals |
| `POST /api/candidates/{id}/id-card-downloads` | Administrator | Note in the log that the ID card was downloaded, because the browser makes the card |
| `GET /api/activity` | Administrator | The activity log, with `actor`, `action`, `page`, `pageSize` |
| `POST /api/auth/logout` | Administrator | Note in the log that the administrator signed out |

To try the administrator endpoints in Swagger, sign in with `POST /api/auth/login`, choose **Authorize** and paste the
`accessToken`.

## Where data is stored

Everything is in `backend/CandidateRegistration.API/App_Data`, which is created on first use and ignored by Git:

- `candidates.csv` holds one record per candidate.
- `activity.csv` holds the activity log.
- `resumes/` and `photos/` hold uploaded files under random names. The CSV records which file belongs to whom.

**Back up this folder.** It is the only copy of the data, and it contains personal information.

Things to know about the CSV file:

- **Open the exported file in Excel, not `candidates.csv`.** Export puts an apostrophe before values that Excel could
  run as formulas (including phone numbers that start with `+`). The stored file keeps the original text. Also, new
  registrations fail with a "temporarily unavailable" message while Excel has the stored file open.
- **Damaged rows** are skipped, logged and left in the file. If the header itself is unreadable, the file is renamed to
  `candidates.corrupt-<time>.csv` and a new one is started.
- **Deleting a candidate** erases their details from the file and deletes their resume and photo. A row with only the ID and the
  status `Deleted` stays, so that the ID is never given to someone else. Backups you made earlier still contain the
  details.
- **Files from earlier versions** are still read. Columns added since then are filled in the next time a candidate
  registers, is given another status or is deleted.
- **Run only one copy of the API** on a data folder. The lock that protects the file works within a single process.

## Activity log

The Activity Log page shows administrators what was done, newest first:

- **Administrator:** signing in and out, viewing a candidate's details, changing a status, downloading a resume or ID card, exporting and deleting.
- **Visitor** (anyone not signed in): registering, being refused, and failed sign-ins, with the address they came from.

Things to know:

- It names candidates by ID only, never by the values they typed. The page looks up the names of candidates who still exist, so a deleted candidate's name disappears from the log too.
- It does not include opening or searching the directory, attempts stopped by the rate limit or by the checks in the form, or sessions that end because the tab is closed or the hour is up.
- There is one administrator account, so the log cannot tell apart people who share it.
- Nothing in the portal can change or empty the log, but anyone with access to the server can edit the file. It keeps growing: to start a new one, stop the API and move `activity.csv` elsewhere.
- If the file cannot be written, for example because it is open in Excel, the action still goes ahead and the missing line goes to the server's own log.

## Rules worth knowing

- An email address or mobile number can register once. If either one is already registered, the application is not saved and the form marks the field that matched. This includes rejected candidates. A deleted candidate can register again.
- A new registration has the status New. Shortlisting, selecting and rejecting can be changed at any time. Deleting cannot be undone.
- An ID card downloads as a PNG image, with a badge across the photo if the candidate is shortlisted, selected or rejected at that moment, or a New tag in the corner. Candidates do not see their status.
- Only UAE mobile numbers are accepted. They can be typed with or without `+971` or the leading `0`, and are always saved as `+9715XXXXXXXX`. The form stops at 10 digits, not counting the country code.
- Every box that is typed in is checked, optional ones too. Names can contain only letters (of any alphabet), spaces, hyphens, apostrophes and periods. Location, address, job title, company, skills, certifications and comments must contain letters, so `12345` is not accepted. Numbers can have 2 decimal places.
- Salaries are monthly amounts in AED. The CSV file holds the number only.
- Sponsorship required is a checkbox. Not ticking it is saved as `No`. It is empty for registrations from before it was added, which is shown as a dash. The directory filter shows those only under All.
- Nationality is optional, and must be a country from the list.
- A LinkedIn link must be a personal profile (`linkedin.com/in/...`) and a GitHub link a user page (`github.com/...`). The form adds `https://` when it is missing. The API requires it.
- These checks, and the one on email addresses, cover the format only. They do not confirm that the address, number or profile exists. The rules are in `CandidateValidator.cs` and `UaeMobileNumber.cs`, and repeated in `contact-validators.ts` and `text-validators.ts`. Change both together.
- Gender is required, and is Male or Female.
- Candidates must be at least 16. The date of birth is typed as `DD/MM/YYYY`, using at most 8 digits and 2 slashes, or chosen from the calendar.
- Resumes can be PDF, DOC or DOCX, up to 5 MB. The extension, content type and first bytes of the file must agree.
- A photo is optional, and can be a JPG or PNG of up to 10 MB. The form crops it to the shape of the ID card, shrinks it to 480 × 600 pixels and drops hidden data such as the location before sending it. Without a photo, the ID card shows initials.
- Each address can make 10 registrations and 5 sign-in attempts per minute.
- The button with the moon or sun switches between dark and light mode. Until someone uses it, the portal follows the device. The choice is remembered in that browser. The ID card looks the same in both.
- An administrator session lasts 60 minutes, and ends when the browser tab closes.

The dropdown values, including the countries, are defined in `CandidateOptions.cs` and repeated in `candidate-options.ts`. Change both together.

## Configuration

Settings are in `appsettings.json`. Any of them can be set as an environment variable, with `__` between the parts.

| Setting | Default | Notes |
|---|---|---|
| `Admin__PasswordHash` | none (`Admin@1234` in development) | `set-admin-password` prints the value to use on a server |
| `Admin__Username` | `admin` | |
| `Jwt__SigningKey` | random at each start | Set at least 32 random characters on a server, or restarts sign everyone out |
| `Jwt__ExpiryMinutes` | `60` | |
| `Cors__AllowedOrigins__0` | none (`http://localhost:4200` in development) | Only needed when the UI is on another address |
| `Storage__DataDirectory` | `App_Data` | |
| `Storage__MaxResumeSizeMb` | `5` | The UI has the same limit in `registration.ts` |
| `Storage__MaxPhotoSizeMb` | `2` | The UI shrinks photos far below this before sending them |
| `RateLimiting__RegistrationsPerMinute` | `10` | |
| `RateLimiting__LoginsPerMinute` | `5` | |

## Deployment

1. Build the UI with `npm run build` and serve `candidate-portal-ui/dist/candidate-portal-ui/browser` as static files,
   returning `index.html` for unknown paths.
2. Publish the API with `dotnet publish -c Release` and forward `/api` on the same address to it.
3. Use HTTPS, and set `Admin__PasswordHash` and `Jwt__SigningKey` as environment variables.

Behind a reverse proxy, every visitor appears to come from the proxy's address and shares one rate limit. Configure
[forwarded headers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer) for your proxy to fix this.
