// @ts-check
import { cp, mkdir, readdir, rm } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'astro/config'

const app = new URL('../src/web/Jordnaer/', import.meta.url)
const appAssets = new URL('wwwroot/_astro/', app)
const appPages = new URL('StaticPages/', app)

/**
 * Hands the build to the ASP.NET app: assets go in wwwroot, where the app compresses them, and HTML goes outside it,
 * so each page has only the URL the app maps it to.
 * @returns {import('astro').AstroIntegration}
 */
function publishToApp() {
  return {
    name: 'publish-to-app',
    hooks: {
      // Before the build, because publicDir would otherwise copy the previous assets into the new build
      'astro:build:start': async () => {
        for (const folder of [appAssets, appPages]) {
          await rm(folder, { recursive: true, force: true })
          await mkdir(folder, { recursive: true })
        }
      },
      'astro:build:done': async ({ dir }) => {
        for (const file of await readdir(dir, { recursive: true })) {
          if (file.endsWith('.html')) {
            await cp(new URL(file.replaceAll('\\', '/'), dir), new URL(file.replaceAll('\\', '/'), appPages))
          }
        }
        await cp(new URL('_astro/', dir), appAssets, { recursive: true })
      },
    },
  }
}

export default defineConfig({
  site: 'https://mini-moeder.dk',
  trailingSlash: 'never',
  // Inline the CSS, so the first paint doesn't wait for more requests
  build: { format: 'file', inlineStylesheets: 'always' },
  // Share fonts, images and icons with the app
  publicDir: fileURLToPath(new URL('wwwroot/', app)),
  integrations: [publishToApp()],
})
