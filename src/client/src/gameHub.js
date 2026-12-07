import {  HubConnectionBuilder  } from "@microsoft/signalr";

// The real-time connection to the server for multiplayer.
// It is opened only in multiplayer, so single player doesn't keep a connection open.
let connection = null;

// Connects to the game hub with the logged-in user's token.
// Returns the connection, so the multiplayer screens can call hub methods and listen to messages from the server.
export async function connectToGame() {
    connection = new HubConnectionBuilder()
        .withUrl("/hubs/game", {
            // browsers can't send headers when opening a WebSocket,
            // so SignalR puts this token in the URL as access_token
            accessTokenFactory: () => localStorage.getItem("token"),
        })
        .build();

    await connection.start();
    return connection;
}

// Closes the connection when the user leaves multiplayer.
export async function disconnectFromGame() {
    if(connection === null) return;

    await connection.stop();
    connection = null;
}
