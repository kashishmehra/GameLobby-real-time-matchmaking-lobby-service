import {
  HubConnection,
  HubConnectionBuilder,
  LogLevel,
} from "@microsoft/signalr";
import { tokenStore } from "./api";

function build(path: string): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(path, { accessTokenFactory: () => tokenStore.get() ?? "" })
    .withAutomaticReconnect([0, 1000, 2000, 5000, 10000])
    .configureLogging(LogLevel.Warning)
    .build();
}

export const createMatchmakingConnection = () => build("/hubs/matchmaking");
export const createLobbyConnection = () => build("/hubs/lobby");
export const createPartyConnection = () => build("/hubs/party");
