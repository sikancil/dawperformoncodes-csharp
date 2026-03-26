import * as signalR from '@microsoft/signalr';
import type { ConnectionState, MessagePill } from '../types';

const HUB_URL = import.meta.env.VITE_HUB_URL || 'http://localhost:15100/chathub';

/**
 * SignalR service for real-time WebSocket communication
 * Handles connection management and event registration
 */
export class SignalRService {
  private connection: signalR.HubConnection | null = null;
  private username: string = '';
  private connectionState: ConnectionState = 'disconnected';
  private listeners: Map<string, Set<(...args: any[]) => void>> = new Map();

  /**
   * Connect to the SignalR hub with a username
   */
  async connect(username: string): Promise<void> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      console.log('[SignalR] Already connected');
      return;
    }

    this.username = username;
    this.connectionState = 'connecting';

    try {
      this.connection = new signalR.HubConnectionBuilder()
        .withUrl(`${HUB_URL}?username=${encodeURIComponent(username)}`, {
          skipNegotiation: false,
          withCredentials: true,
        })
        .withAutomaticReconnect({
          nextRetryDelayInMilliseconds: (retryContext) => {
            this.connectionState = 'reconnecting';
            this.notifyListeners('connectionState', this.connectionState);
            return Math.min(retryContext.previousRetryCount * 1000, 10000);
          },
        })
        .configureLogging(signalR.LogLevel.Information)
        .build();

      // Register default event handlers
      this.registerDefaultHandlers();

      // Re-register all stored listeners with the new connection
      this.reregisterAllListeners();

      // Start connection
      await this.connection.start();
      this.connectionState = 'connected';
      this.notifyListeners('connectionState', this.connectionState);
      console.log('[SignalR] Connected successfully');
    } catch (error) {
      console.error('[SignalR] Connection failed:', error);
      this.connectionState = 'disconnected';
      this.notifyListeners('connectionState', this.connectionState);
      throw error;
    }
  }

  /**
   * Disconnect from the hub
   */
  async disconnect(): Promise<void> {
    if (this.connection) {
      await this.connection.stop();
      this.connection = null;
      this.connectionState = 'disconnected';
      this.notifyListeners('connectionState', this.connectionState);
      console.log('[SignalR] Disconnected');
    }
  }

  /**
   * Send a broadcast message to all users
   */
  async sendMessage(message: string, pills?: MessagePill[]): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('SendMessage', this.username, message, pills);
  }

  /**
   * Send an AI message and receive streaming response
   */
  async sendAIMessage(message: string, pills?: MessagePill[]): Promise<void> {
    console.log('[SignalR] sendAIMessage called', { username: this.username, message, pills, pillsCount: pills?.length || 0, hasConnection: !!this.connection });
    if (!this.connection) {
      console.error('[SignalR] sendAIMessage failed: No connection');
      throw new Error('Not connected');
    }
    try {
      console.log('[SignalR] Invoking SendAIMessage...', { username: this.username, message, pills, pillsCount: pills?.length || 0 });
      await this.connection.invoke('SendAIMessage', this.username, message, pills);
      console.log('[SignalR] SendAIMessage invoke completed');
    } catch (error) {
      console.error('[SignalR] SendAIMessage invoke failed:', error);
      throw error;
    }
  }

  /**
   * Process an AI command
   */
  async processAICommand(command: string, pills?: MessagePill[]): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('ProcessAICommand', command, pills);
  }

  /**
   * Send a private message to a specific user
   */
  async sendPrivateMessage(toUser: string, message: string, pills?: MessagePill[]): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('SendPrivateMessage', toUser, this.username, message, pills);
  }

  /**
   * Join a room
   */
  async joinRoom(roomName: string): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('JoinRoom', roomName);
  }

  /**
   * Leave a room
   */
  async leaveRoom(roomName: string): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('LeaveRoom', roomName);
  }

  /**
   * Send a message to a room
   */
  async sendRoomMessage(roomName: string, message: string): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('SendRoomMessage', roomName, this.username, message);
  }

  /**
   * Send typing indicator
   */
  async sendTyping(): Promise<void> {
    if (!this.connection) {
      throw new Error('Not connected');
    }
    await this.connection.invoke('Typing', this.username);
  }

  /**
   * Register an event listener
   */
  on(event: string, callback: (...args: any[]) => void): void {
    if (!this.listeners.has(event)) {
      this.listeners.set(event, new Set());
    }
    this.listeners.get(event)!.add(callback);

    // Also register with SignalR connection if it exists
    if (this.connection) {
      this.connection.on(event, callback);
    }
  }

  /**
   * Unregister an event listener
   */
  off(event: string, callback: (...args: any[]) => void): void {
    const eventListeners = this.listeners.get(event);
    if (eventListeners) {
      eventListeners.delete(callback);
      if (this.connection) {
        this.connection.off(event, callback);
      }
    }
  }

  /**
   * Get current connection state
   */
  getConnectionState(): ConnectionState {
    return this.connectionState;
  }

  /**
   * Check if connected
   */
  isConnected(): boolean {
    return this.connectionState === 'connected';
  }

  /**
   * Get current username
   */
  getUsername(): string {
    return this.username;
  }

  private registerDefaultHandlers(): void {
    if (!this.connection) return;

    // Reconnection handler
    this.connection.onreconnecting(() => {
      this.connectionState = 'reconnecting';
      this.notifyListeners('connectionState', this.connectionState);
    });

    this.connection.onreconnected(() => {
      this.connectionState = 'connected';
      this.notifyListeners('connectionState', this.connectionState);
    });

    this.connection.onclose(() => {
      this.connectionState = 'disconnected';
      this.notifyListeners('connectionState', this.connectionState);
    });
  }

  /**
   * Re-register all stored listeners with the current connection
   * Called after a new connection is created
   */
  private reregisterAllListeners(): void {
    if (!this.connection) return;

    this.listeners.forEach((callbacks, event) => {
      callbacks.forEach(callback => {
        this.connection!.on(event, callback);
      });
    });
  }

  private notifyListeners(event: string, ...args: any[]): void {
    const listeners = this.listeners.get(event);
    if (listeners) {
      listeners.forEach(callback => {
        try {
          callback(...args);
        } catch (error) {
          console.error(`[SignalR] Error in listener for ${event}:`, error);
        }
      });
    }
  }
}

// Export singleton instance
export const signalRService = new SignalRService();
