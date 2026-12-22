// El paquete solo declara `main` (UMD). Se importa su build ESM para que esbuild lo empaquete sin aviso; los tipos son los del paquete.
declare module 'sweetalert2/dist/sweetalert2.esm.all.js' {
  import Swal from 'sweetalert2';
  export default Swal;
}
