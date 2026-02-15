import { useSyncExternalStore } from "react";

export type MockBinding<T> = {
  get: () => T;
  set: (value: T) => void;
  subscribe: (listener: () => void) => () => void;
};

export function createBinding<T>(initialValue: T): MockBinding<T> {
  let value = initialValue;
  const listeners = new Set<() => void>();

  return {
    get: () => value,
    set: (nextValue: T) => {
      value = nextValue;
      listeners.forEach((listener) => listener());
    },
    subscribe: (listener: () => void) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

export function useValue<T>(binding: MockBinding<T>): T {
  return useSyncExternalStore(binding.subscribe, binding.get, binding.get);
}

export function bindValue<T>(_domain: string, _key: string, defaultValue?: T): MockBinding<T | undefined> {
  return createBinding<T | undefined>(defaultValue);
}

export function trigger(_domain: string, _key: string, ..._args: unknown[]): void {
  // Preview harness does not use string-based triggers.
}
