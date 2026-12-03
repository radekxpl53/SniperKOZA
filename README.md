# SniperKOZA

**SniperKOZA** to platforma do analizy meczów CS2 Premier i szukania 5-osobowych składów. System pobiera dane z powtórek `.dem`, wylicza rozmyty profil stylu gry (FCM) oraz ocenia synergię drużyny (ANFIS). Na tej podstawie rekrutacja LFG dopasowuje graczy do brakujących ról w zespole.

## Zespół

- **Radosław:** `identity` (JWT, TOTP, Steam Link), dynamiczne obrazki, Panel Admina, `squads` (CRUD, Team Builder), Docker Compose i migracje EF Core.
- **Jakub:** Steam Web API, mikroserwis typu `headless` Steam GC Worker (`Node.js`), `FastAPI` + `demoparser2`, `matches` + upload `.dem`, modele FCM i ANFIS.
- **Wiktor:** szkielet SPA (motyw, błędy HTTP, `novalidate`), `billing` (portfel PLN, promocje, Hangfire UTC), LFG (CRUD, dopasowanie), raporty PDF (`QuestPDF`).

## Kontenery

1. `postgres` – PostgreSQL 18 (schematy: `identity`, `squads`, `matches`, `billing`)
2. `redis` – Redis 7 (kolejki zadań, rate-limiting i cache)
3. `backend` – ASP.NET Core `.NET 10` (API, EF Core, Hangfire, Swagger)
4. `frontend` – React 19 + Vite
5. `steam-gc` – mikroserwis typu `headless` Steam GC Worker (`Node.js`)
6. `fuzzy-ai` – Python FastAPI + `demoparser2`

## Uruchomienie

```bash
cp .env.example .env
docker compose up --build
```
