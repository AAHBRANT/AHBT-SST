# Cria na Meta (WABA AAHBRANT) o modelo itens_a_regularizar (cabeçalho com a logo, texto, botão "Ver no SST").
# Token: variável de ambiente WA_TOKEN (lida do secret whatsapptoken do sst-api-hml); nunca é mostrado nem salvo.
import json, os, sys, urllib.request, urllib.parse

API = "https://graph.facebook.com/v23.0"
WABA = "1725828512595652"
BASE = "https://sst-web-hml.kindground-7a44c4f0.brazilsouth.azurecontainerapps.io/"
IMG = sys.argv[1]
token = os.environ["WA_TOKEN"].strip()

def req(url, data=None, headers=None, method=None):
    r = urllib.request.Request(url, data=data, headers=headers or {}, method=method)
    try:
        with urllib.request.urlopen(r) as resp: return json.load(resp)
    except urllib.error.HTTPError as e:
        print("ERRO", e.code, e.read().decode("utf-8", "replace")); sys.exit(1)

app = req(f"{API}/debug_token?input_token={token}&access_token={token}")["data"]["app_id"]
dados = open(IMG, "rb").read()
sess = req(f"{API}/{app}/uploads?" + urllib.parse.urlencode({"file_name": "cabecalho.png", "file_length": len(dados), "file_type": "image/png", "access_token": token}), data=b"", method="POST")
h = req(f"{API}/{sess['id']}", data=dados, headers={"Authorization": f"OAuth {token}", "file_offset": "0", "Content-Type": "application/octet-stream"}, method="POST")["h"]

corpo = ("Olá, {{1}}.\n\nHá *{{2}} a regularizar* nas suas obras.\n\n*Por tipo:* {{3}}\n*Por obra:* {{4}}\n*Mais antigo:* {{5}}\n\n"
         "Toque em Ver no SST para abrir a lista completa. Este aviso se repete nos dias escolhidos até tudo ser regularizado.\n\n"
         "Mensagem automática do SST-APP · AAHBRANT")
payload = {
    "name": "itens_a_regularizar", "language": "pt_BR", "category": "UTILITY",
    "components": [
        {"type": "HEADER", "format": "IMAGE", "example": {"header_handle": [h]}},
        {"type": "BODY", "text": corpo, "example": {"body_text": [["Wellington", "4 itens", "Exames da função: 2 · Ação de plano: 2",
            "Beira Rio: 3 · Ponte Rio Cuiá: 1", "Exames do PCMSO de Gilton Pereira Miranda (Beira Rio), há 161 dias"]]}},
        {"type": "BUTTONS", "buttons": [{"type": "URL", "text": "Ver no SST", "url": BASE + "{{1}}",
            "example": [BASE + "itens-a-regularizar?wa=abc123"]}]},
    ],
}
r = req(f"{API}/{WABA}/message_templates", data=json.dumps(payload).encode("utf-8"),
        headers={"Authorization": f"Bearer {token}", "Content-Type": "application/json; charset=utf-8"}, method="POST")
print("OK", r.get("id"), r.get("status"), r.get("category"))
