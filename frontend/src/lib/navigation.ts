/**
 * Full-page navigation. Use it when the server must handle the request: OAuth starts and
 * downloads cannot run through the client-side router.
 */
export function redirectTo(href: string) {
  window.location.assign(href)
}
