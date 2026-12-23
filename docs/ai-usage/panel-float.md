# panel-float

- Herramienta y modelo: Kiro (pp-frontend-engineer), modelo Auto.
- Prompt recibido (anonimizado): el usuario rechazó la columna reservada y la tarjeta superpuesta; eligió el diseño A, panel "Elegidas" en el margen derecho del contenido; si no hay hueco, el bloque se mueve a la izquierda sin achicar la tabla.
- Objetivo: la tabla y la tarjeta de cupo nunca se tapan ni se encogen.
- Resultado: panel fijo de 300 px en el margen derecho desde 1668 px; el bloque main se desplaza a la izquierda (left, 260 ms) solo lo justo. Bajo 1668 px se usa la hoja inferior. Toca styles.css (regla de main).
- Verificación: ng build y ng test de invoices en verde. Sin prueba visual en navegador.

Decisión del candidato:
