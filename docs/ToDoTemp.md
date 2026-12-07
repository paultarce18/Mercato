# Temporary To-Do

Phase 3 is closed (2026-12-08). Next: Phase 4 — Auth v1, Identity + JWT (see `docs/PLAN.md` §7).
The full list of known issues is in the Phase 3 entry of `docs/DECISIONS.md`.

- [ ] Refresh the Claude project knowledge copies (ARCHITECTURE, DBArchitecture, DECISIONS, PLAN, LearningProcess, CLAUDE) and add SQLLearning.
- [ ] Merge `phase/03_ApiCore` into `main` (pull request `03_ApiCore`), then branch `phase/04_AuthIdentityJwt`.
- [ ] Register for the free MediatR Community licence key and store it in user-secrets as `MediatR:LicenseKey` (removes the start-up warning).
- [ ] Tidy: remove the learning notes kept as comments in `ProductsController.cs` and `Program.cs` (they are in `LearningProcess.md` §9), and the commented `OwnsOne(...)` block in `ProductConfiguration`.
- [ ] Delete or git-ignore `FirstMercatoRun.txt` in the repo root, if it is still there.
- [ ] Optional: `restart: unless-stopped` for the `sqlserver` service in `deploy/compose/infra.yml`.
- [ ] Carried into Phase 4 (need the admin role anyway): activate / deactivate / update vendor, rename / deactivate category, admin category list, `GET` single category and vendor, list vendors, a vendor's list of its vendor orders.
