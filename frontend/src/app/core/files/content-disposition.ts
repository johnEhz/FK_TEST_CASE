/**
 * Nombre de archivo de la cabecera Content-Disposition (`filename="..."` o `filename*=UTF-8''...`).
 * Devuelve `null` si no viene. Solo se queda con el último tramo del nombre, nunca con rutas.
 */
export function filenameFrom(header: string | null): string | null {
  if (!header) return null;
  const star = /filename\*\s*=\s*(?:UTF-8|utf-8)''([^;]+)/.exec(header);
  const plain = /filename\s*=\s*(?:"([^"]*)"|([^;]+))/.exec(header);
  let name = star ? safeDecode(star[1].trim()) : (plain?.[1] ?? plain?.[2] ?? '').trim();
  name = name.split(/[\\/]/).pop() ?? '';
  return name.length > 0 ? name : null;
}

function safeDecode(value: string): string {
  try {
    return decodeURIComponent(value);
  } catch {
    return value;
  }
}
