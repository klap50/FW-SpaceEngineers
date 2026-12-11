# QA NSS 2.2.4

Fecha de importación: 2026-12-09. Cuatro ciclos consecutivos reportados por el operador; quinto en curso. La transferencia adaptativa ya se observó exitosa a 3.042 m/s; no se declara RC1 hasta completar la validación acordada. Se observaron transiciones ALIGN/LATERAL repetitivas que no impidieron el avance en el registro observado. No se han corregido en esta importación.

Con PAM apagado, nave detenida y registro previo respaldado, ejecutar individualmente: SAFE, LOGCLEAR (opcional), REC ON, PAMAUTO, GUARD, PAMDOCK ON, LIVE. Arrancar PAM desde una posición válida. Supervisar retorno, transferencia, frenado, estabilización, docking, descarga, recarga y nueva salida. Si falla: SAFE, REC OFF, esperar autosave y ejecutar fwlogs. No borrar Storage para evitar recuperación segura.

Los límites de 70 m y 6 m/s de admisión son experimentales y dependen de la estimación de frenado; el entorno debe estar libre de obstáculos y la Rorqual estable. El controlador de docking se conserva sin cambios. La prueba en juego no se sustituye por tests Python.
