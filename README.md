# SmartPantry

Este repositorio corresponde al Trabajo Práctico Integrador de la asignatura Desarrollo de Software de la carrera de Ingeniería en Sistemas, UTN FRCU.

## Integrantes

- [Dacuez, Abril](https://github.com/AbrilDacuez)
- [Díaz, Emmanuel](https://github.com/emmanueldiaz707)
- [Farabello, Luciana](https://github.com/farabelloLuciana)
- [Rodríguez, Rodrigo](https://github.com/NTVG-Rodri)

## Propósito

El trabajo práctico final consiste en desarrollar una aplicación web que ayude a las personas a consultar información pública de alimentos envasados, organizar una despensa personal y reconocer posibles incompatibilidades con sus preferencias alimentarias. La aplicación no brinda diagnóstico ni recomendación médica: presenta información proveniente de una fuente externa y la contrasta con preferencias configuradas por el usuario.

## Cómo ejecutar

### Requisitos previos

- .NET 10.0 SDK (o Visual Studio 2022 / 2026 con carga de trabajo de Desarrollo de ASP.NET y web)
- Node.js 24.15.0 o superior
- Yarn 1.22.x
- SQL Server LocalDB (incluido con Visual Studio), Developer o Express
- SQL Server Management Studio (SSMS)
- ABP Studio
- Git

## Configuración Local

La cadena de conexión base `ConnectionStrings:Default` está configurada en los siguientes archivos `appsettings.json`:

1. `src/SmartPantry.DbMigrator/appsettings.json`
2. `src/SmartPantry.HttpApi.Host/appsettings.json`

### Cadena de conexión estándar (Instancia Local)

Por defecto, ambos archivos `appsettings.json` están configurados con **SQL Server LocalDB**:

```
Server=(LocalDb)\MSSQLLocalDB;Database=SmartPantry;Trusted_Connection=True;TrustServerCertificate=true
```

**Alternativa para SQL Server Express:** si en el entorno se utiliza **SQL Server Express** en lugar de LocalDB, reemplazar la cadena de conexión en ambos archivos `appsettings.json` (antes de ejecutar `SmartPantry.DbMigrator`) por:

```
Server=localhost\SQLEXPRESS;Database=SmartPantry;Trusted_Connection=True;TrustServerCertificate=True;
```
*(En formato JSON, la barra invertida debe escribirse escapada como `\\`, por ejemplo `Server=localhost\\SQLEXPRESS;...`.)*

### Variables de configuración de Open Food Facts

La integración con la API pública de Open Food Facts utiliza valores por defecto listos para funcionar (sin claves privadas) y puede personalizarse bajo la sección `"OpenFoodFacts"` en `src/SmartPantry.HttpApi.Host/appsettings.json` o mediante variables de entorno con prefijo `OpenFoodFacts__`:

```json
"OpenFoodFacts": {
  "ProductApiBaseUrl": "https://world.openfoodfacts.org/api/v3/",
  "SearchEndpointUrl": "https://search.openfoodfacts.org/search",
  "TimeoutSeconds": 15,
  "UserAgent": "SmartPantryUTN/1.0 (+https://github.com/ds-2026-grupo-02/SmartPantry)"
}
```

- `ProductApiBaseUrl`: URL base de la API v3 utilizada para consultar productos por código de barras (`product/{barcode}`).
- `SearchEndpointUrl`: Endpoint utilizado para la búsqueda paginada de productos por texto.
- `TimeoutSeconds`: Tiempo máximo de espera (en segundos) por solicitud HTTP externa.
- `UserAgent`: Cabecera `User-Agent` identificatoria requerida por las políticas de uso de Open Food Facts.

### Puesta en marcha

Para compilar y ejecutar la aplicación de forma local, siga estos pasos:

#### 1. Backend y Base de Datos (.NET)

Abrir una consola en la raíz de la solución y restaurar las dependencias del backend:

```
dotnet restore SmartPantry.slnx
```

Instalar las librerías web requeridas por ABP Framework:

```
abp install-libs
```

Ejecutar la aplicación de migración para crear la base de datos SmartPantry y cargar los datos iniciales (seeding):

```
dotnet run --project src/SmartPantry.DbMigrator/SmartPantry.DbMigrator.csproj
```

Iniciar el host de la API Web:

```
dotnet run --project src/SmartPantry.HttpApi.Host/SmartPantry.HttpApi.Host.csproj
```

URL de la API: `https://localhost:44374` (Swagger UI: `https://localhost:44374/swagger`)

#### 2. Frontend (Angular)

Navegar al directorio del cliente web:

```
cd angular
```

Instalar los paquetes de Node:

```
yarn install
```

Iniciar el servidor de desarrollo de Angular:

```
yarn start
```

URL de la Aplicación Web: `http://localhost:4200`

#### 3. Inicio y detención rápida en Windows (opcional)

Una vez ejecutados `SmartPantry.DbMigrator` y `yarn install`, es posible iniciar tanto el backend como el frontend en un solo paso desde la raíz del repositorio ejecutando `iniciar.bat` (o `.\iniciar.ps1`), y detener ambos servicios con `detener.bat` (o `.\detener.ps1`):

```
.\iniciar.bat
.\detener.bat
```

### Verificación 

Comandos ejecutados y verificados para asegurar la calidad antes del despliegue en la integración continua:

#### Backend (.NET)

Compilar la solución completa:

```
dotnet build SmartPantry.slnx --configuration Release
```

Ejecutar suite de pruebas unitarias e integración:

```
dotnet test SmartPantry.slnx --configuration Release --no-build
```

Ejecutar medición de cobertura sobre las pruebas unitarias (`SmartPantry.Domain` y `SmartPantry.Application`) utilizando `CodeCoverage.runsettings` (excluye ensamblados de prueba, DTOs, migraciones, código autogenerado y archivos de arranque):

```
dotnet test test/SmartPantry.Domain.Tests/SmartPantry.Domain.Tests.csproj --configuration Release --no-build --settings CodeCoverage.runsettings --collect:"Code Coverage;Format=Cobertura" --results-directory TestResults/Coverage

dotnet test test/SmartPantry.Application.Tests/SmartPantry.Application.Tests.csproj --configuration Release --no-build --settings CodeCoverage.runsettings --collect:"Code Coverage;Format=Cobertura" --results-directory TestResults/Coverage
```

Los reportes `.cobertura.xml` generados en `TestResults/Coverage` permiten verificar el cálculo consolidado `100 × lines-covered / lines-valid` (umbral objetivo ≥ 70%).

#### Frontend (Angular)

Compilar el cliente Angular:

```
yarn build
```

Ejecutar pruebas del cliente web:

```
yarn test --watch=false
```

### Estructura de la solución

Esta es una aplicación monolítica en capas que consta de las siguientes aplicaciones:

- `angular`: Aplicación frontend en Angular.
- `SmartPantry.DbMigrator`: Una aplicación de consola que aplica las migraciones y realiza la carga inicial de datos (seeding). Es útil tanto en entornos de desarrollo como de producción.
- `SmartPantry.HttpApi.Host`: Aplicación API en ASP.NET Core que se utiliza para exponer los servicios web/APIs a los clientes.

## Evidencia de integración externa (Open Food Facts)

La aplicación consulta en tiempo real el catálogo público de Open Food Facts a través de `OpenFoodFactsProductCatalogClient` (`IExternalProductCatalogClient`), normalizando los campos recibidos según los límites de dominio (`ProductoConsts`) y persistiendo una traza auditable de cada llamada HTTP en `RegistroLlamadaExterna` (`TipoOperacion`, `FechaHoraUtc`, `DuracionMs`, `Resultado` y `CodigoHttp`).

Para comprobar la integración en funcionamiento:

1. Iniciar el backend (`https://localhost:44374`) y el frontend (`http://localhost:4200`), e iniciar sesión en la aplicación web.
2. En el buscador de productos, consultar un código de barras real (por ejemplo, `3017620422003`) o realizar una búsqueda por texto (por ejemplo, `"nutella"`), verificando los datos nutricionales, ingredientes y alérgenos recuperados desde Open Food Facts.
3. Con un usuario administrador (permiso `SmartPantry.Metricas.CatalogoExterno`), abrir `/admin/metrics` en el frontend o consultar `GET https://localhost:44374/api/app/metricas-catalogo-externo/resumen` en Swagger para verificar el registro de llamadas externas, la tasa de éxito y las métricas de latencia.

## Documentación técnica (Wiki)

Para consultar los diagramas UML, la arquitectura y las decisiones de diseño del equipo, ver la [Wiki del repositorio](https://github.com/ds-2026-grupo-02/SmartPantry/wiki):

- [Modelo de dominio y decisiones de diseño](https://github.com/ds-2026-grupo-02/SmartPantry/wiki/Modelo-de-dominio)
- [Arquitectura y despliegue](https://github.com/ds-2026-grupo-02/SmartPantry/wiki/Arquitectura-y-despliegue)
