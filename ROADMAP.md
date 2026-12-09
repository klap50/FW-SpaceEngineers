# Roadmap de FW-SpaceEngineers

Suite de scripts C# para bloques programables de Space Engineers 1. El objetivo es automatizar la navegación, reducir el riesgo de colisiones, acoplarse a conectores en movimiento e integrarse con PAM (Path Auto Miner).

## Hitos propuestos

1. **Navegación autónoma.** Definir la configuración mínima de la nave, el seguimiento de puntos de ruta y los comandos de pausa y aborto. Validar el recorrido y la detención controlada en un mundo de prueba.
2. **Seguridad anticolisión.** Incorporar detección de obstáculos y límites de velocidad según la distancia de frenado. Validar el frenado ante obstáculos y la respuesta cuando falten datos de los sensores.
3. **Docking dinámico.** Validar primero el acople a un conector fijo. Después, probar el seguimiento de un conector en movimiento, la alineación final y el aborto seguro si se pierde la referencia.
4. **Integración con PAM.** Definir qué sistema controla la nave en cada etapa y cómo se transfiere el control. Validar un ciclo de minería, retorno y acople, incluida la recuperación tras una interrupción.

## Validación

Registrar para cada prueba la configuración de la nave, las condiciones del escenario y el resultado. Antes de ampliar el alcance de cada hito, comprobar el aborto seguro y la recuperación del control manual.
