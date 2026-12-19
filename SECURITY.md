# Security policy

PMS is a personal project maintained by one person. The code is public so it can be read; changes to it are not open to the public.

## Reporting a vulnerability

Please report security problems **privately**, not in a public issue or pull request:

1. Open the repository's **Security** tab.
2. Choose **Report a vulnerability** (GitHub private vulnerability reporting).
3. Describe what you found, how to reproduce it, and what it affects.

You will get a reply on that report. Please don't share the details publicly until a fix has been released.

## Scope

In scope: the backend API (`src/Backend`), the Angular frontend (`src/Frontend`), the database schema and migrations, and the GitHub Actions workflows (`.github/workflows`).

Out of scope: findings that need access the attacker shouldn't already have (a stolen admin password, a compromised machine), denial of service by sheer traffic volume, and reports produced only by an automated scanner with no working proof.

## How the repository is protected

- Only the owner can push. Outside contributors can only open pull requests from a fork, and nothing reaches `master` without a pull request that the owner merges.
- `master` can't be force-pushed or deleted.
- Workflows run with a read-only `GITHUB_TOKEN` by default. Pull requests from forks get no secrets, and their workflows wait for the owner's approval before they run.
- Secrets never live in the repository (see `CLAUDE.md`, "No secrets in source control"); CI scans every push with gitleaks, and GitHub secret scanning with push protection is on.
