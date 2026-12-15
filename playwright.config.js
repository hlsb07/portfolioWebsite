const { defineConfig } = require('@playwright/test');
module.exports = defineConfig({ testDir: './tests/browser', use: { baseURL: 'http://127.0.0.1:4189', browserName: 'chromium', headless: true }, webServer: { command: 'python -m http.server 4189 --bind 127.0.0.1 --directory frontend/public', url: 'http://127.0.0.1:4189', reuseExistingServer: false } });
