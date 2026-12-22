# fix-ui-01 (FIX-UI-01)

- Herramienta/modelo: Kiro Crew, pp-frontend-engineer (modelo Auto).
- Seed: corregir UI-01 (tabla de cotización a 360 px), UI-02, UI-03, UI-05, UI-06 de docs/reviews/rev-ui.md; UI-04 fuera de alcance.
- Resultado: tarjetas por factura en items-table bajo 600 px (data-label + CSS); estado leído una vez; cabecera Valor con class="num"; padding-bottom de body y safe-area en las barras fijas móviles; Manrope en WOFF2 (160 KB a 54 KB) con TTF de respaldo. El WOFF2 se generó una vez con fontTools+brotli (herramienta local, sin dependencia nueva en el proyecto).
- Verificación: ng build sin advertencias; ng test 92/92. No se verificó visualmente a 360 px ni con lector de pantalla.