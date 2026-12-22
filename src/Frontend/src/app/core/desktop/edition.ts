import { environment } from '../../../environments/environment';

/**
 * Which edition this build is (`npm run build:desktop` is the one-shop, one-PC edition). The one
 * place the frontend asks: screens read `IS_DESKTOP` and nothing else (docs/desktop-implementation-plan.md).
 */
export const IS_DESKTOP = environment.edition === 'desktop';
