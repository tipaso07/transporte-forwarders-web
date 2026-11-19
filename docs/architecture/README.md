# Arquitectura de Transporte Forwarders

## Aplicaciones

- `apps/web`: sitio institucional público desplegado en `transportefwd.pe`.
- `apps/portal`: extranet de clientes desplegada en `portal.transportefwd.pe`.
- `apps/api`: backend ASP.NET Core desplegado independientemente.

## Principios

1. La web pública no accede directamente a la base de datos.
2. El portal consume casos de uso expuestos por la API.
3. La API inicia como monolito modular, no como microservicios.
4. DDD se aplica solo donde existan reglas de negocio reales.
5. Los módulos no consultan directamente las tablas de otros módulos.
6. Autenticación, autorización y auditoría se implementarán antes de manejar datos reales.
7. Los contratos públicos se versionan y comparten mediante `packages/contracts`.

## Identidad visual compartida

La paleta oficial (`#000059`, `#ffffff`, `#329ad6`) y sus colores neutrales viven en `packages/ui/src/tokens.css`. Poppins es la única familia tipográfica.
