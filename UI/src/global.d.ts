declare module "cs2/modding" {
  export type ModRegistrar = (registry: any) => void;
}

declare module "cs2/api" {
  export function createBinding<T>(initialValue: T): any;
  export function bindValue<T>(domain: string, key: string, defaultValue?: T): any;
  export function trigger(domain: string, key: string, ...args: any[]): void;
  export function useValue<T>(binding: any): T;
}

declare module "cs2/ui" {
  export const Button: any;
  export const Tooltip: any;
}

declare module "mod.json" {
  const value: { id: string };
  export default value;
}

declare module "*.module.scss" {
  const classes: Record<string, string>;
  export default classes;
}

declare module "*.svg" {
  const src: string;
  export default src;
}
