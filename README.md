# PathLens

Network-aware application monitoring and root cause analysis (graduation project 2026-2027).
PathLens puts application traces and network metrics on one topology map, so you can see whether a slow
request is the app, the database or the network. In Phase 2 it also finds the cause by itself and we
measure how accurate it is with real faults.

**Status:** Phase 1 is done. Phase 2 is built and evaluated ([results](docs/evaluation/phase2-results/README.md)); the plan is in
[`docs/PathLens Phase 2 Execution Plan.md`](docs/PathLens%20Phase%202%20Execution%20Plan.md).

## Run it

You need **Docker** (Docker Desktop on Windows or Mac) and **Git**. On Windows, run the commands in
**Git Bash**. It works on Windows with Docker Desktop and on Linux (CI starts it on every push to `main` and `omar`, and on every pull request).

**1. Get the code and make your settings file**

```bash
git clone https://github.com/Ommmarr111/pathlens.git
cd pathlens
cp .env.example .env
```

Open `.env` and replace every `change-me` with a password of your own. `.env` stays on your machine
and is never committed.

**2. Start everything** (the lab, the back-end, the UI, Grafana)

```bash
docker compose --profile lab up -d --build
```

The first run downloads and builds the images, so it takes a while. Later runs are quick.

**3. Open it**

| What | Address | Notes |
|---|---|---|
| PathLens UI | http://localhost:4173 | Log in with `AUTH_ADMIN_USERNAME` / `AUTH_ADMIN_PASSWORD` (or the viewer pair) from `.env` |
| Back-end health | the status pills at the top of the UI (`GET /api/health`, needs a login) | Shows `degraded` for the first 1 to 2 minutes, until Tempo is ready |
| Grafana | http://localhost:3000 | User `admin`, password `GRAFANA_ADMIN_PASSWORD` from `.env` |
| Prometheus | http://localhost:9090 | Lab profile only |
| Tempo | http://localhost:3200 | API only (the back-end and Grafana read traces from it) |
| Checkout demo app | http://localhost:8081 | Gets about 5 requests a second from the lab's `client` |

**4. Check that everything works** (optional, about 10 minutes)

```bash
bash scripts/e2e/e2e.sh
```

It ends with `E2E OK`. Add `--fresh` to start from a clean machine (it deletes this project's
containers and volumes first). The full walkthrough is in [`docs/demo-script.md`](docs/demo-script.md).

**5. Stop it**

```bash
docker compose --profile lab down       # stop, keep the data
docker compose --profile lab down -v    # stop and delete the data too
```

### Without the lab

To work on the back-end or the UI without the network lab, use the `no-lab` profile. It starts small
stand-ins for checkout and its database instead of the routers.

```bash
docker compose --profile no-lab up -d --build
```

Never run both profiles at the same time. Stop one before you start the other.

### Another network

PathLens draws and watches the network of a topology file. Two ways to load one:

- In the UI, as admin: Topology page, "Load a network", choose the file. The page lists what is wrong in the file, or shows
  the network before you use it.
- At start-up: `TOPOLOGY_FILE=path/to/file.yaml` in `.env`, then `docker compose --profile lab up -d`.

[`lab/topology.yaml`](lab/topology.yaml) is a complete example. A network loaded this way stays grey until Prometheus has
measurements with its node and interface names. A network loaded in the UI stays until another one is loaded or the file changes.

To really run the network of a file, with a container for every device, use one command (Git Bash on Windows). It stops what is
running first; the stored incidents stay.

```bash
bash lab/network.sh up lab/examples/shop.yaml     # start it: every link and node gets its colour
bash lab/network.sh break L7                      # cut a link, or: break L7 slow, break L7 lossy
bash lab/network.sh repair L7
bash lab/network.sh down                          # stop it; the usual command starts the normal lab again
```

After a broken link the incident opens in some seconds, and its diagnosis is there about a minute later. More in
[`lab/README.md`](lab/README.md#another-network).

### If something goes wrong

| Problem | What to do |
|---|---|
| A port is already in use | Change `BACKEND_PORT`, `FRONTEND_PORT` or `GRAFANA_PORT` in `.env`, then start again |
| Health shows `degraded` right after start | Wait 1 to 2 minutes for Tempo, then reload |
| Every page shows an internal error after an update | The database is older than the code. Upgrade it, and keep the incidents: [`db/platform`](db/platform/README.md#an-existing-database) |
| An incident says `slow` although nothing is broken | The computer is busy: a healthy network answers in about 5 ms, and 15 ms opens an incident. Wait some minutes after the start, close other programs, or give Docker more memory. A link broken while an incident is open gets no incident of its own |
| A service keeps restarting | `docker compose --profile lab logs <service>` shows why |
| Login fails | The user name must be an e-mail, exactly as `AUTH_ADMIN_USERNAME` in `.env`. Users are created only on a new database volume: after changing them, `docker compose down -v` |
| `E2E NOT OK` | The `FAIL` lines name the step. Run `bash scripts/e2e/e2e.sh` again once Tempo is ready |

## Work on one part

Each folder has its own README with the commands for day-to-day work.

| Part | Folder | Quick start | Owner |
|---|---|---|---|
| Back-end (ASP.NET Core, .NET 10) | [`backend`](backend/README.md) | `dotnet test`, `dotnet run --project src/PathLens.Api` | Omar |
| UI (React, Vite) | [`frontend`](frontend/README.md) | `npm ci`, then `npm run dev` (http://localhost:5173) | Abdaltwab |
| Network lab and `topology.yaml` | [`lab`](lab/README.md) | `bash lab/lab-check.sh` (prints `LAB OK`) | George, Ali |
| Helper scripts (Python) | [`scripts`](scripts/README.md) | Seed, Grafana dashboard, end-to-end test | George, Raghad |
| AI service (Python) | [`ai-service`](ai-service/README.md) | `python3 -m unittest discover -s ai-service/tests` | Raghad |
| AI contracts | [`contracts/ai`](contracts/ai) | Evidence bundle and analysis result schemas | Raghad |

Other folders: `contracts` (the API contract, `openapi.yaml`), `db` (database scripts), `demo/checkout`
(the demo app), `ops` (Collector, Tempo, Prometheus and Grafana settings), `docs` (all documents).

## Documents

| What | Where |
|---|---|
| What we are building | [`docs/PathLens Proposal.md`](docs/PathLens%20Proposal.md) |
| Phase 2 plan and tasks | [`docs/PathLens Phase 2 Execution Plan.md`](docs/PathLens%20Phase%202%20Execution%20Plan.md) |
| Phase 2 technical design | [`docs/architecture/PathLens Phase 2 Technical Baseline.md`](docs/architecture/PathLens%20Phase%202%20Technical%20Baseline.md) |
| API contract | [`contracts/openapi.yaml`](contracts/openapi.yaml) |
| Decisions | [`docs/decisions.md`](docs/decisions.md) |
| Everything else | [`docs/README.md`](docs/README.md) |

## How we work

- Work on your own branch and open a pull request to `main`. Back-end work goes on the `omar` branch.
- Only Omar merges into `main`, and CI must be green first.
- Any change to the API contract needs Omar's approval (label the pull request `contract-change`).
- Never commit passwords, keys or `.env`. Put new settings in `.env.example` with a placeholder.
- Docker images are pinned to a version, never `latest`.
- Blocked for more than a day? Say so in the group and name who you are waiting for.

## Team

Omar Ahmed (back-end lead, integration) · Raghad Soliman (AI service, evaluation) ·
Abdaltwab Sayed (front-end) · George Amged (network, lab) · Ali Mohamed (network, lab)
