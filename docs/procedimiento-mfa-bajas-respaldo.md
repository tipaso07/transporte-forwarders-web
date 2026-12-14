# Operación del portal durante el piloto

## Alta y reemplazo de MFA

Microsoft Authenticator verifica el segundo factor de Administración y Operaciones. En cada inicio de sesión, el usuario introduce su contraseña y después el código de seis dígitos. El primer acceso con MFA requiere además una activación de un solo uso.

1. Administración confirma la identidad, la aprobación del acceso y el rol. Registra quién autorizó el alta y quién la ejecutará.
2. El encargado entrega el código de activación por un canal privado tras verificar al titular. En la prueba local, el código caduca a los 30 minutos.
3. El usuario inicia sesión. En Microsoft Authenticator agrega una cuenta de tipo **Otra cuenta**, escanea el QR del portal e introduce el código de seis dígitos. Si no puede escanearlo, puede ingresar la clave de configuración manualmente.
4. El usuario guarda los diez códigos de respaldo en su gestor de contraseñas y comprueba un nuevo inicio de sesión. Cada código de respaldo se usa una sola vez y sigue requiriendo la contraseña de la cuenta.
5. Si pierde o cambia el teléfono, puede iniciar sesión con un código de respaldo. Para reemplazar el autenticador, el encargado verifica la identidad por un canal independiente y registra la aprobación. El reemplazo local revoca las sesiones, la clave anterior y los códigos de respaldo previos. El titular registra el teléfono nuevo y confirma el ingreso antes de cerrar el caso.

La recuperación de contraseña conserva el autenticador y sus códigos de respaldo. Registra el resultado de cada alta o reemplazo en la bitácora, sin guardar contraseñas, QR, códigos ni claves.

### Repetir el flujo en local

Usa la base dedicada `transfwd_mfa_dev` en loopback, una cuenta ficticia `@example.invalid` y `Portal__RequireStaffMfa=true`. Desde la raíz del repositorio, con la API compilada y las variables locales configuradas, ejecuta el comando de alta o reemplazo que corresponda.

```powershell
$env:StaffMfa__Email = 'admin@example.invalid'
dotnet run --project apps/api/TransporteForwarders.Api.csproj --no-build --no-launch-profile -- --issue-staff-mfa
# Para reemplazar un autenticador ya activo, usar --replace-staff-mfa en el mismo comando.
```

La [suite local de MFA](../apps/api/scripts/Test-StaffMfaLocal.ps1) comprueba el enrolamiento, los permisos y el uso único de los códigos de respaldo. La opción `-ReplaceExisting` ensaya el reemplazo sobre las cuentas ficticias existentes. Los comandos de alta y reemplazo están limitados al entorno local de desarrollo. El proceso autorizado para cuentas reales sigue pendiente.

## Baja de accesos

Recibe la solicitud por el canal interno y confirma la persona, empresa o rol, el motivo y la fecha efectiva. Para una baja urgente, aplica la revocación y compruébala en una sesión que estuviera abierta antes de la baja. Guarda en la bitácora el responsable, la fecha y el resultado.

| Perfil | Acción | Comprobación |
| --- | --- | --- |
| Cliente | Administración abre **Intranet → Empresas**, selecciona la empresa y usa **Desactivar acceso** sobre la cuenta activa. Para cambiar el titular, da de baja el anterior antes de generar la nueva invitación. | La sesión y el siguiente inicio de sesión quedan bloqueados. Los pedidos y el historial siguen asociados a la empresa. La auditoría registra `membership.deactivated`. |
| Conductor | Operaciones o Administración abre **Intranet → Conductores**, selecciona la cuenta y confirma **Desactivar**. Operaciones revisa y reasigna los viajes pendientes. | La sesión anterior pierde el acceso y el conductor no puede volver a iniciar sesión ni avanzar un viaje. Se conserva el historial y queda el evento `driver.deactivated`. |
| Administración y Operaciones | Desde una cuenta de Administración que inició sesión con MFA, abre **Intranet → Cuentas internas**, verifica el nombre y correo y confirma **Dar de baja**. Tu propia baja la debe ejecutar otro administrador. | En la siguiente solicitud, las sesiones existentes pierden acceso. Los inicios de sesión nuevos y las verificaciones de MFA pendientes se rechazan. El evento auditado `staff.deactivated` conserva el administrador que ejecutó la baja, la cuenta afectada y la fecha. |

Una baja interna elimina el autenticador y sus códigos de respaldo. Si la respuesta se pierde, repetir la baja conserva un solo evento de auditoría. Para comprobar una baja en local, inicia sesión con el usuario ficticio en otro navegador o perfil antes de darlo de baja. Luego recarga una pantalla privada e intenta volver a iniciar sesión. Comprueba también que la cuenta que hizo la baja conserva el acceso.

Si la baja afecta a una invitación pendiente, confirma si debe revocarse como parte del caso. La baja de una cuenta tampoco elimina por sí sola la clave del seguimiento público de un pedido. Operaciones puede rotar o revocar esa clave desde el pedido si también se necesita retirar dicho acceso.

## Respaldo y restauración de PostgreSQL

1. Confirma servidor, base de origen y responsable. Usa herramientas PostgreSQL compatibles con la versión del servidor y credenciales del gestor de secretos. Guarda el respaldo en almacenamiento cifrado de acceso limitado.
2. Genera un respaldo lógico en formato personalizado. Conserva el hash SHA-256 y registra versión, fecha y resultado. Comprueba que `pg_restore --list` puede leer el archivo.
3. Crea una base vacía, con nombre diferente, en un entorno aislado. Revísala antes de ejecutar `pg_restore`. Restaura en una sola transacción y detén la operación si hay un error. Usa solo respaldos de un origen de confianza.
4. Compara inventario y recuentos de tablas, huellas de datos de una muestra controlada, historial de migraciones, restricciones, índices, secuencias y auditoría. Apunta una API aislada a la copia y verifica `/ready`, acceso por rol y revocación. Mantén los proveedores externos desactivados durante el ensayo.
5. Para recuperar un entorno completo, coordina por separado los roles y permisos de PostgreSQL, los objetos privados de R2 y las claves persistentes de Data Protection con su protección de acceso. Esas claves se necesitan para leer las claves de MFA guardadas por el portal. Antes de volver a habilitar un servicio real, concilia las bajas y los cambios de acceso ocurridos después de la copia.

Ejemplo con dos bases de prueba de nombres distintos y conexión local ya autenticada. Detén la ejecución ante cualquier error. Conserva el archivo fuera del repositorio.

```powershell
pg_dump -h 127.0.0.1 -Fc -f portal-qa.dump transfwd_mfa_dev
pg_restore --list portal-qa.dump
Get-FileHash portal-qa.dump -Algorithm SHA256
createdb -h 127.0.0.1 -T template0 transfwd_restored_qa
pg_restore -h 127.0.0.1 --single-transaction --exit-on-error -d transfwd_restored_qa portal-qa.dump
```

## Resultado del ensayo local del 13/12/2026

PostgreSQL 18 en Windows, con cuatro cuentas ficticias y dos bases separadas. La restauración preservó los recuentos y las huellas de datos de las 30 tablas del esquema `tf`, las 16 migraciones, 305 restricciones, 93 índices y 6 disparadores. La API respondió en `/ready` con la copia. El administrador inició sesión con un código de respaldo, se rechazó su reutilización y conservó sus permisos. Al dar de baja una cuenta cliente, se rechazaron la sesión anterior y el nuevo inicio de sesión. El cliente de la otra empresa conservó el acceso.

Queda pendiente repetir el ensayo con el entorno de infraestructura aprobado y validar allí la recuperación de las claves de Data Protection, los documentos de R2 y los permisos de PostgreSQL. Los proveedores externos permanecieron desactivados durante la prueba.

[Documentación de pg_dump](https://www.postgresql.org/docs/18/app-pgdump.html) · [Documentación de pg_restore](https://www.postgresql.org/docs/18/app-pgrestore.html)
