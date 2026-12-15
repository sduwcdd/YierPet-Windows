import type { PetSettings } from './desktopApi';

type EventHandler = (event: { payload: unknown }) => void;
type WebView = {
  postMessage(command: string): void;
  addEventListener(name: 'message', callback: (message: MessageEvent) => void): void;
};

const view = (window as Window & { chrome?: { webview?: WebView } }).chrome?.webview;
if (view) {
  const handlers = new Map<string, EventHandler>();
  const settings = new Promise<PetSettings>(resolve => handlers.set('settings', e => resolve(e.payload as PetSettings)));
  view.addEventListener('message', ({ data }) => handlers.get(data.event)?.(data));
  const host = {
    async listen<T>(event: string, callback: (e: { payload: T }) => void) {
      handlers.set(event, callback as EventHandler);
      return () => { handlers.delete(event); };
    },
  };
  window.__TAURI__ = {
    window: { getCurrentWindow: () => host },
    core: {
      async invoke<T>(command: string): Promise<T> {
        view.postMessage(command);
        if (command === 'get_pet_settings') return await settings as T;
        return undefined as T;
      },
    },
  };
}

export function sceneReady() { view?.postMessage('ready'); }
export function sceneFailed() { view?.postMessage('failed'); }
