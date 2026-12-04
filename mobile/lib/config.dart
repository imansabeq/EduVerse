// ---------------------------------------------------------------------------
// EduVerse mobile: the ONE place that holds the backend address.
//
// Pick the line that matches where you run the app (only the first one is
// active, the others are shown for reference):
//
//   Android emulator ........ http://10.0.2.2:5080      <- default below
//   Linux desktop / Chrome .. http://localhost:5080
//   Real phone (same Wi-Fi) . http://<your-LAN-IP>:5080  (example: http://192.168.1.20:5080)
//
// You can also change it without editing code: on the login screen tap the
// gear icon ("Server address"). The value you type there is remembered.
// ---------------------------------------------------------------------------

/// Default backend address used the first time the app starts.
const String defaultApiBaseUrl = String.fromEnvironment(
  'API_BASE_URL',
  defaultValue: 'http://10.0.2.2:5080', // Android emulator. For desktop/web use http://localhost:5080
);
