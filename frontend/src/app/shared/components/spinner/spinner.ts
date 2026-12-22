import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Spinner pequeño para botones en curso. Decorativo: el texto del botón y aria-busy dicen el estado. */
@Component({
  selector: 'app-spinner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './spinner.html',
  styleUrl: './spinner.css',
})
export class Spinner {}
