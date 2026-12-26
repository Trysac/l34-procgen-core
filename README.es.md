# Seedworks

**Misma semilla, mismo mundo — en C#, en C++ y en el navegador.**

[Read in English](README.md) · [Playground](https://seedworks.josemiguelgomez.dev) · [Generadores](docs/generators/README.md) ·
[Contrato de determinismo](docs/determinism.md) · [Guía de usuario](docs/user-guide/README.md)

![Playground de Seedworks: terrain.fbm con su hash y estadísticas](docs/img/preview.png)

<img src="docs/img/playground-desktop-dark.png" alt="Playground, tema oscuro, dungeon.graph" width="49%"> <img src="docs/img/compare-dark.png" alt="Página de comparación C# vs C++ vs WebAssembly" width="49%">

<img src="docs/img/playground-mobile-light.png" alt="Playground en el móvil, tema claro" width="24%"> <img src="docs/img/playground-mobile-dark.png" alt="Playground en el móvil, tema oscuro" width="24%">

## El problema
Una semilla es una promesa: *escribe 404 y tendrás esta mazmorra*. La promesa se rompe en cuanto
el mapa se genera en más de un sitio —el cliente de Unity, el servidor en C++, una vista web—
porque cada entorno tiene su propio generador aleatorio, su redondeo de coma flotante y su orden
de contenedores. Seedworks convierte la promesa en algo verificable: una petición produce **los
mismos bytes canónicos y el mismo SHA-256** en todos los entornos.

## Qué hace
- **13 generadores en 5 familias:** laberintos (`backtracker`, `prim`, `kruskal`, `wilson`,
  `eller`, `growing_tree`), cuevas por autómata celular, terreno fBm entero, rutas de tower
  defense, mazmorras BSP y por grafo (inicio, jefe, llave, tesoro), WFC por mosaicos y plantas de
  edificio con colocación de módulos.
- **Dos implementaciones, una especificación:** C# (`netstandard2.1` para Unity 6, `net10.0`
  para servidores) y C++20, ambas siguiendo [`spec/ALGORITHMS.md`](spec/ALGORITHMS.md) sorteo a
  sorteo. La de C++ la escribió un agente independiente solo a partir del texto y acertó 260/260
  hashes dorados en su primera compilación ([hallazgos](cpp/SPEC-FINDINGS.md)).
- **WebAssembly** del núcleo C++ y un [playground](web/) con enlaces compartibles y botón
  "verificar hash".
- **CLI `pgk`** idéntica en los dos lenguajes.
- *Vídeo: próximamente.*

## Cifras clave
| Métrica | Valor |
|---|---|
| Casos dorados (13 generadores × 4 tamaños × 5 semillas) | 260/260 en C#, C++ nativo y C++→WASM |
| Diff cruzado C# vs C++ | 0 desacuerdos en 100 013 peticiones aleatorias |
| Cobertura de líneas de la librería C# | 96,4 % |
| Pruebas | 397 (C#, C++, web) |
| Módulo WASM | 94 KB con gzip |
| Dependencias en tiempo de ejecución | 0 |

## Inicio rápido
```bash
node tools/task.mjs setup     # .NET 10, Zig (clang/libc++), CMake y Ninja fijados en .tools/
node tools/task.mjs ci        # = make ci: compila, prueba, dorados ×3, diff cruzado, esquemas, seguridad
cd web && npm run dev         # playground en http://127.0.0.1:23400
```
Integración con Unity y Unreal: [docs/engine-integration.md](docs/engine-integration.md).
Cómo se construyó (tiempo, tokens, errores): [informe de desarrollo](docs/development-report.md).

*El núcleo es libre; los editores, la colocación de prefabs y el arte están en los Trysac Kits
para Unity y Unreal.* MIT © José Miguel Gómez (Trysac).
