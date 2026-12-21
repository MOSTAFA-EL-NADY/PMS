import { ErrorHandler, Injectable, inject } from '@angular/core';
import { ClientLogService } from './client-log.service';

/**
 * Angular's last stop for errors nobody caught: still printed to the console as before, and sent
 * to the server log by ClientLogService (signed-in users only).
 */
@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private clientLog = inject(ClientLogService);

  handleError(error: unknown): void {
    console.error('ERROR', error); // as Angular's default handler prints it
    this.clientLog.report(error);
  }
}
