# Transporte Forwarders

Monorepo de la web institucional, la extranet de clientes y la API de Transporte Forwarders S.A.C.

## Estructura

```text
apps/
  web/       Sitio público Next.js
  portal/    Extranet Next.js
  api/       API ASP.NET Core
packages/
  ui/        Identidad visual compartida
  contracts/ Contratos TypeScript
  config/    Configuración compartida
docs/
  architecture/
```

## Desarrollo local

```powershell
npm install
npm run dev:web
npm run dev:portal
npm run build:api
```

- Web pública: `http://localhost:3000`
- Portal: `http://localhost:3001`
- API: ejecutar `dotnet run --project apps/api`

## Despliegues

- El proyecto Vercel de `transportefwd.pe` debe usar `apps/web` como Root Directory.
- El proyecto Vercel de `portal.transportefwd.pe` debe usar `apps/portal` como Root Directory.
- La API se despliega de forma independiente y no comparte acceso directo a la base de datos con las aplicaciones web.

Consulta [la documentación de arquitectura](docs/architecture/README.md) antes de agregar módulos de negocio.
