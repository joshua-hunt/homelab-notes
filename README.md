# homelab-notes

A small notes app for practising containers, CI/CD and deployment.

```
browser -> web (nginx) -> api (.NET 10) -> db (PostgreSQL 18)
```

| Folder | Contents |
|---|---|
| `frontend/` | Static page, served by nginx, which also forwards `/api` to the backend |
| `backend/` | .NET minimal API and its tests |
| `database/` | Table definition, run when the database is first created |

Only `web` is published. It can't reach the database directly, and the database has no internet access.

## Run it

Needs Docker with Compose.

```bash
cp .env.example .env    # then set DB_PASSWORD and BIND_IP
docker compose up -d --build
```

Open `http://<BIND_IP>:8080`.

| Task | Command |
|---|---|
| See status | `docker compose ps` |
| Follow the logs | `docker compose logs -f` |
| Stop, keeping the notes | `docker compose down` |
| Stop and **delete all notes** | `docker compose down -v` |

## Run the tests

They use a fake data store, so they don't need PostgreSQL.

```bash
docker run --rm -v "$PWD/backend":/src:ro mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c 'cp -r /src /tmp/work && dotnet test /tmp/work/tests/Api.Tests'
```

## CI/CD

| Workflow | Runs on | What it does |
|---|---|---|
| `ci.yml` | Pull requests to `main` | Runs the tests, then builds and smoke tests the containers |
| `publish.yml` | Merges to `main` | Builds and smoke tests the images, then pushes them to GitHub Container Registry. After approval, deploys them |

Images are tagged with the commit they were built from, and `latest`.

### Deployment

The `deploy` job waits for approval in the `production` environment, then runs on a self-hosted runner on the server. The runner connects out to GitHub, so the server needs no open ports.

The runner's user can't use Docker or log in. Its only `sudo` right is `deploy-notes <commit>`, which accepts only commits on `main`, checks the app's health, and goes back to the previous version if the new one fails.

To set up a server, clone this repo on it and create a `.env` file, then:

1. Get a token from **Settings > Actions > Runners > New self-hosted runner**. It lasts one hour.
2. Run `sudo bash scripts/setup-server.sh .env` and paste the token when asked.

Run it again after changing `scripts/deploy.sh`, because the server uses its own installed copy.

## API

| Method | Path | Result |
|---|---|---|
| `GET` | `/api/health` | `200`, or `503` if the database is unavailable |
| `GET` | `/api/notes` | Newest 100 notes |
| `POST` | `/api/notes` | Adds a note from `{ "text": "..." }`, 1 to 500 characters |
| `DELETE` | `/api/notes/{id}` | Deletes a note |

There is no login, so don't expose it to the internet.
