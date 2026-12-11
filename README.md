# FW-SpaceEngineers

**Asistencia de vuelo y acople para naves mineras en Space Engineers 1.** FW-SpaceEngineers reúne scripts C# para bloques programables que ayudan a vigilar el trayecto, acercar la minera a un puerto y registrar lo que pasó durante la maniobra.

Si ya usás **PAM (Path Auto Miner)** para tus recorridos de minería, podés sumar FW-NSS para supervisar el vuelo y probar el acople asistido. En la configuración minera, **FW-NSS corre en la nave y FW-DDS en la base o nave nodriza**. FW-DDS transmite por IGC la posición y orientación del puerto para que FW-NSS pueda alinearse con el conector.

## Qué podés automatizar

- **Asistencia de navegación y anticolisión.** FW-NSS usa cámaras y sensores para vigilar la trayectoria. En modo `MONITOR` informa el estado. Con la protección activa puede intervenir y ordenar una detención ante determinadas condiciones de riesgo.
- **Aproximación y acople asistido (docking).** FW-NSS usa la referencia del puerto para orientar la nave y controlar el acercamiento. La versión `2.2.6-alpha1` agrega una prealineación experimental para iniciar la aproximación desde un desplazamiento lateral.
- **Integración con PAM.** La suite incluye una transferencia experimental de control para el acople. Para probar la prealineación de esta alpha, iniciá el acople manualmente y mantené PAM y `PAMDOCK` apagados.
- **Diagnóstico de vuelo.** El Flight Recorder registra muestras y eventos. Con `fwlogs` podés extraerlos de una partida guardada para revisar la maniobra.

## Módulos

| Componente | Versión | Función |
|---|---|---|
| [FW-NSS](scripts/FW-NSS/) | 2.2.6-alpha1 | Asistencia de vuelo, anticolisión, acople y registro a bordo. |
| [FW-DDS](scripts/FW-DDS/) | 0.2 | Baliza de acople que publica la posición y orientación del puerto por IGC. |
| [FW-Defense](scripts/FW-Defense/) | 1.2 | Defensa y telemetría. |
| [FW-CommandOS](scripts/FW-CommandOS/) | 2 | Panel de mando y telemetría. |
| [fwlogs](tools/fwlogs.py) | Snapshot actual | Extracción de registros desde XML local o Kubernetes. |

**Para empezar**, leé la [guía de FW-NSS](scripts/FW-NSS/README.txt) y la de [FW-DDS](scripts/FW-DDS/README.txt). Para la primera prueba de esta alpha, elegí un puerto fijo y despejado, empezá con la minera detenida y comprobá las seis cámaras antes de iniciar el acople.

> **English overview.** C# programmable block scripts for Space Engineers 1 mining ships. FW-NSS provides collision monitoring, assisted docking, experimental PAM handover and a flight recorder. FW-DDS broadcasts the docking port pose over IGC.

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
