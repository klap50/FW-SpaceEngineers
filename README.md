# FW-SpaceEngineers

Suite de scripts C# para Programmable Blocks de Space Engineers 1 y herramientas de diagnóstico. Proyecto FWCorp.

## Componentes actuales

| Componente | Versión | Función |
|---|---|---|
| FW-NSS | 2.2.6-alpha1 | Anticolisión, docking dinámico, transferencia adaptativa con PAM y Flight Recorder. Candidato en QA, no estable declarado. |
| FW-DDS | 0.2 | Difusión IGC de la pose del puerto. |
| FW-Defense | 1.2 | Defensa / telemetría. |
| FW-CommandOS | 2 | Panel de mando y telemetría. |
| fwlogs | snapshot actual | Extracción de registros desde XML local o Kubernetes. |

`scripts/` es la fuente de trabajo; `archive/` contiene las versiones originales recuperadas, no un historial Git reconstruido. Los archivos C# actuales se conservaron byte por byte. Los README históricos pueden describir configuraciones anteriores. `versions.json` registra las versiones y hashes de los fuentes importados (proveniencia, no un control de cambios futuros).

## Instalación y pruebas

```sh
python3 -m unittest discover -s tests -v
python3 tools/package.py
```

Los ZIP se generan en `dist/`. Desde Fish, para instalar NSS (con `$SE` apuntando al directorio SpaceEngineers):

```fish
unzip dist/FW-NSS-v2.2.6-alpha1.zip -d "$SE/IngameScripts/local/"
```

Seleccionar el script en el Programmable Block `CPU-FWNavigation` y compilar manualmente con la minera detenida y PAM apagado. Ver `scripts/FW-NSS/README.txt`. El documento `docs/QA.md` conserva el plan de QA de la versión 2.2.4.

## Collector

```sh
mkdir -p ~/.local/bin
install -m 755 tools/fwlogs.py ~/.local/bin/fwlogs
fwlogs
```

Usa kubectl en modo lectura y el contexto activo. Defaults: namespace `space-engineers`, deployment `space-engineers-server`, mundo `MES`, grid `FW-Miner-Mk4-02`. Se pueden configurar con `fwlogs --help`. Lee hasta el último autosave, no telemetría en vivo. También admite `fwlogs archivo.sbs`. Los resultados se guardan en `FW-logs/`.

## CI y flujo Git

GitHub Actions ejecuta pruebas sintéticas del collector, empaqueta los cuatro scripts y publica artefactos descargables por ejecución. No compila C# contra la API del juego ni instala scripts en el servidor. No hay despliegue ArgoCD todavía. Usar ramas y pull requests; reservar tags para versiones aprobadas. No publicar partidas, logs reales, credenciales ni código de terceros sin autorización.

## Alcance de esta importación

No se recuperó FW-EnergyControl como fuente independiente. PAM es una dependencia externa y no se redistribuye. No se ha elegido licencia; el propietario debe decidirla antes de autorizar reutilización externa. No se incluyen archivos del mundo ni registros privados. No se incluyen manifiestos Kubernetes reales ni credenciales. Los archivos de archivo se conservan para referencia, no para instalación simultánea.
