export function env(name: string): string {
  const v = process.env[name];
  if (!v) throw new Error(`missing env ${name}`);
  return v;
}

export const baseUrl = (): string => env('PUBLIC_BASE_URL').replace(/\/+$/, '');
