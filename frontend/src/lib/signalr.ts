import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'

/** Hub paths are proxied by Vite in dev (`/hubs` -> API) and served same-origin in prod. */
export function createHubConnection(path: string): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(path)
    .withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000])
    .configureLogging(import.meta.env.DEV ? LogLevel.Information : LogLevel.Warning)
    .build()
}
