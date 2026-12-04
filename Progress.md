# 📓 ResQ – Daily Progress

## Day 1 – Requirements, Proposal, Roles and Workflow
**Date:** 23 Nov 2026

**Completed:**
- ✅ Studied the project requirements.
- ✅ Wrote the Project Proposal (problem, solution, objectives, scope, technologies, external APIs).
- ✅ Created the User Roles and Permissions table (Citizen, Administrator, Response Team).
- ✅ Designed the System Workflow diagram (14 steps).
- ✅ Created this GitHub repository with README.md and Progress.md.
- ✅ Registered for the AI service (Google Gemini) and email service (Brevo).

**Challenges:**
- Understanding the full workflow and the responsibilities of each role.

**Next (Day 2):**
- Use Case Diagram, ERD, and SQL Server database design.

---

## Day 2 – Use Case Diagram, ERD and Database Design
**Date:** 23 Nov 2026

**Completed:**
- ✅ Created the Use Case Diagram (Citizen, Administrator, Response Team, AI Service, Email Service).
- ✅ Created the ERD with 16 tables, primary keys, foreign keys and relationships.
- ✅ Documented one-to-many relationships (e.g. User → Incidents) and many-to-many relationships (Users ↔ ResponseTeams via TeamMembers).
- ✅ Designed the SQL Server database (ResQDB) with field names, data types and rules for every table.

**Challenges:**
- Understanding primary keys, foreign keys and the difference between one-to-many and many-to-many.

**Next (Day 3):**
- Create the ASP.NET Core solution, configure the project layers, and connect SQL Server with EF Core.

---

## Days 3-7 - Core API (finished 28 Nov 2026)
- Solution, database, Identity + JWT, incidents, categories, images, validation, search, error handling, Postman tests.

## Days 8-16 - AI, maps, workflow, notifications, website (29-30 Nov 2026)
- Dashboard, teams, audit logs, Gemini AI with fallback, assignments, map, SignalR, email service, duplicates, website for 3 roles.

## Days 17-20 - Charts, testing, documentation (1-2 Dec 2026)
- Charts and CSV export, 46 xUnit tests, 57 Postman requests, 26 browser checks, report, diagrams and slides.

**Challenges:** the AI service was often busy (solved with a backup model and keyword fallback).
**Not verified yet:** real email delivery (needs the Brevo key).
