import { API_BASE_URL } from './apiBase';

// Trilha de assinatura (09/12/2026): o botão do aviso no WhatsApp abre o G-SST com ?wa={token}. Ao carregar,
// registra "abriu o link" (rota pública, só aceita o token) e tira o parâmetro da barra de endereço.
// Roda uma vez, antes do login: o token sozinho basta e não depende de quem está logado.
export function registrarCliqueWhatsApp(): void {
  try {
    const url = new URL(window.location.href);
    // O botão do WhatsApp abre /acidentes/{id} (caminho), mas o app usa HashRouter: vira /#/acidentes/{id}.
    if (url.pathname.length > 1 && !url.hash && !/\.[a-z0-9]+$/i.test(url.pathname)) {
      url.hash = `#${url.pathname}`;
      url.pathname = '/';
      window.history.replaceState(window.history.state, '', url.pathname + url.search + url.hash);
    }
    const token = url.searchParams.get('wa');
    if (!token || !/^[0-9a-fA-F]{8,32}$/.test(token)) return;
    url.searchParams.delete('wa');
    window.history.replaceState(window.history.state, '', url.pathname + url.search + url.hash);
    void fetch(`${API_BASE_URL}/api/whatsapp/clique/${encodeURIComponent(token)}`, { method: 'POST', keepalive: true }).catch(
      () => undefined,
    );
  } catch {
    // Nunca atrapalha a abertura do sistema.
  }
}
