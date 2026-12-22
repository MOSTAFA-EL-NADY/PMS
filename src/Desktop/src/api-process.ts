import { ChildProcess, spawn } from 'node:child_process';
import http from 'node:http';
import net from 'node:net';
import path from 'node:path';

const HEALTH_TIMEOUT_MS = 180_000;
const HEALTH_POLL_MS = 500;
const STOP_TIMEOUT_MS = 45_000;
const LOG_TAIL_LINES = 30;

/** A free port on 127.0.0.1 for the API. */
export function freePort(): Promise<number> {
  return new Promise((resolve, reject) => {
    const server = net.createServer();
    server.unref();
    server.on('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const address = server.address();
      const port = typeof address === 'object' && address ? address.port : 0;
      server.close(() => resolve(port));
    });
  });
}

export interface ApiOptions {
  executable: string;
  port: number;
  webRoot: string;
  postgresBin: string;
  dataRoot: string;
  appVersion: string;
}

/**
 * The PMS API (with its own PostgreSQL) as a child of the window. It listens on 127.0.0.1 only. It
 * stops when we close its standard input (graceful: it stops PostgreSQL too) or when this process
 * is gone (its watchdog), so nothing is left running after the window closes.
 */
export class ApiProcess {
  private child: ChildProcess | null = null;
  private readonly tail: string[] = [];
  private exited = false;

  constructor(private readonly options: ApiOptions) {}

  get origin(): string {
    return `http://127.0.0.1:${this.options.port}`;
  }

  /** The API's last lines of output, for the error window. Never holds a secret (the API doesn't log any). */
  get lastOutput(): string {
    return this.tail.join('\n');
  }

  start(): void {
    const env: NodeJS.ProcessEnv = {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Desktop',
      DOTNET_ENVIRONMENT: 'Desktop',
      Hosting__Mode: 'Desktop',
      Desktop__Port: String(this.options.port),
      Desktop__ParentProcessId: String(process.pid),
      Desktop__StopOnStdinClose: 'true',
      Desktop__AppVersion: this.options.appVersion,
      Desktop__WebRoot: this.options.webRoot,
      Desktop__PostgresBinPath: this.options.postgresBin,
    };
    if (this.options.dataRoot) env.Desktop__DataRoot = this.options.dataRoot;

    this.child = spawn(this.options.executable, [], {
      cwd: path.dirname(this.options.executable),
      env,
      stdio: ['pipe', 'pipe', 'pipe'],
      windowsHide: true,
    });
    const remember = (chunk: Buffer) => {
      for (const line of chunk.toString('utf8').split(/\r?\n/).filter(Boolean)) {
        this.tail.push(line);
        if (this.tail.length > LOG_TAIL_LINES) this.tail.shift();
      }
    };
    this.child.stdout?.on('data', remember);
    this.child.stderr?.on('data', remember);
    this.child.on('exit', () => { this.exited = true; });
  }

  /** Waits until /health answers; false if the API exited or never answered. */
  async waitUntilReady(): Promise<boolean> {
    const deadline = Date.now() + HEALTH_TIMEOUT_MS;
    while (Date.now() < deadline) {
      if (this.exited) return false;
      if (await this.healthy()) return true;
      await new Promise(resolve => setTimeout(resolve, HEALTH_POLL_MS));
    }
    return false;
  }

  /** Asks the API to stop (closing its input), waits, and only then forces it. */
  async stop(): Promise<void> {
    const child = this.child;
    if (!child || this.exited) return;
    const done = new Promise<void>(resolve => child.once('exit', () => resolve()));
    child.stdin?.end();
    const timedOut = await Promise.race([done.then(() => false), new Promise<boolean>(r => setTimeout(() => r(true), STOP_TIMEOUT_MS))]);
    if (timedOut && !this.exited) child.kill();
  }

  private healthy(): Promise<boolean> {
    return new Promise(resolve => {
      const request = http.get(`${this.origin}/health`, response => {
        response.resume();
        resolve(response.statusCode === 200);
      });
      request.on('error', () => resolve(false));
      request.setTimeout(2_000, () => { request.destroy(); resolve(false); });
    });
  }
}
