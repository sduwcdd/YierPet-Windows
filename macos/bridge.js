// Install before the same offline scene that WebView2 uses on Windows.
let sceneMessage;
window.receivePet = data => sceneMessage?.({data});
window.chrome = { webview: {
  addEventListener: (_,callback) => { sceneMessage = callback; },
  postMessage: command => window.webkit.messageHandlers.pet.postMessage(command)
} };
