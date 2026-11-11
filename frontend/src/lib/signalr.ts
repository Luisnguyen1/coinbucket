import {
  HubConnectionBuilder,
  LogLevel,
  type HubConnection,
  type IHttpConnectionOptions,
} from '@microsoft/signalr'

/** Hub paths are proxied by Vite in dev (`/hubs` -> API) and served same-origin in prod. */
export function createHubConnection(
  path: string,
  /**
   * Bearer token supply for authenticated hubs. WebSockets cannot carry an Authorization
   * header in browsers, so SignalR falls back to an `access_token` query parameter for the
   * WS transport and a header for negotiate/SSE/long-polling. Read fresh per request.
   */
  options: Pick<IHttpConnectionOptions, 'accessTokenFactory'> = {},
): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(path, options)
    .withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000])
    .configureLogging(import.meta.env.DEV ? LogLevel.Information : LogLevel.Warning)
    .build()
}
