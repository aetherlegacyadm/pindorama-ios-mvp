# Aether Legacy: War of Pindorama — MVP Nativo iOS

Cliente próprio enxuto em **Unity `6000.6.7f1`** conectado diretamente ao servidor HTTP/JSON oficial (`LAN/server/__main__.py`), estruturado para gerar um **`.ipa` não assinado** (`ARM64` + `Metal`, iOS 13.0+) pronto para os jogadores assinarem com **ESign, GBox, Scarlet, Feather, AltStore ou Sideloadly** — sem chave de desenvolvedor Apple paga.

## O que já está incluído neste MVP

- **Rede compatível com o servidor `rev 891`:** [PindoramaApiClient.cs](Assets/Scripts/Net/PindoramaApiClient.cs) e [PindoramaModels.cs](Assets/Scripts/Net/PindoramaModels.cs) cobrem `/health`, `/auth/google/start`, `/enroll`, `/join`, `/spawn`, `/move`, `/state`, `/chat/send`, `/chat/messages` e `/logout`.
- **Terreno `Map0`:** [Map0GroundBuilder.cs](Assets/Scripts/World/Map0GroundBuilder.cs) carrega a malha real medida de `Resources/map0_ground.json` (cópia de `LAN/server/siege_map0.json`, área `X: 36..72, Z: -136..-100`) mais base de solo na `Vila Inicial` (`-10.78, 38.35, -47.46`).
- **Controles touch + desktop:** [TouchControls.cs](Assets/Scripts/Gameplay/TouchControls.cs) traz joystick virtual, arraste de câmera, botões `Atacar`, `Pular`, `Dash`, `Agachar`, `Correr` e `Chat` (com fallback WASD/mouse/Espaço para testes no Windows).
- **Jogadores remotos:** [RemotePeerView.cs](Assets/Scripts/Gameplay/RemotePeerView.cs) faz interpolação/extrapolação suave e exibe nome, nível e barra de vida acima da cabeça.
- **Exportador iOS + CI macOS:** [PindoramaIOSBuild.cs](Assets/Editor/PindoramaIOSBuild.cs) e [.github/workflows/build-ios-ipa.yml](.github/workflows/build-ios-ipa.yml) geram `WarOfPindorama-iOS-Unsigned.ipa` com `CODE_SIGNING_ALLOWED=NO` e sem `_CodeSignature`/`embedded.mobileprovision`.

## Como gerar o `.ipa` não assinado (sem Mac e sem chave Apple)

1. Suba o conteúdo da pasta `Unity/PindoramaIOS/` como raiz de um repositório GitHub.
2. Configure os secrets da sua licença **Unity Personal gratuita** no repositório:
   - `UNITY_LICENSE`
   - `UNITY_EMAIL`
   - `UNITY_PASSWORD`
3. Execute o workflow **Build iOS Unsigned IPA** (aba *Actions* → *Run workflow*).
4. Baixe o artifact **`WarOfPindorama-iOS-Unsigned-IPA`** (`WarOfPindorama-iOS-Unsigned.ipa`).
5. Os jogadores importam e assinam o `.ipa` diretamente no **ESign, GBox, Scarlet, Feather, AltStore ou Sideloadly**.

## Limitações honestas desta primeira entrega (MVP)

- Usa cápsulas/materiais básicos (`Standard`/Metal) como representação visual inicial — ainda não inclui os rigs/animações esqueléticas, inventário, construção, montaria, missões ou combate PvP/cerco completos do Dawnlands nativo.
- O botão `Login Google (Navegador)` abre o endpoint `/auth/google/start` no navegador; a captura automática do retorno (deep link / polling de ticket) e o fluxo de criação de personagem ficam para a próxima etapa.
- No PC local (`Windows`), o Unity `6000.6.7f1` não possui `iOSSupport` instalado; a exportação do projeto Xcode acontece no runner CI (ou após adicionar o módulo `iOS Build Support` no Unity Hub).
