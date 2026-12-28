# War of Pindorama para iOS

Cliente experimental 0.2.0 (4) em Unity 6000.6.7f1 para iOS 15 ou superior, ARM64 e Metal.

## Entrar com a mesma conta

Toque em **Entrar com Google**, escolha a conta usada no Windows ou Android e volte ao jogo depois da autorização no navegador. O cliente consulta o resultado, confirma a identidade e recupera a posição salva. Jogue em um aparelho por vez. Se a assinatura permitir o acesso ao Chaves do iOS, a próxima entrada pode usar a sessão salva.

## O que testar

Confira nome, nível e posição ao trocar de aparelho. Experimente andar pela vila, pular, esquivar, conversar e atacar monstros compartilhados próximos. A representação 3D é simplificada. Fora do terreno disponível a movimentação é limitada. Personalização nativa, inventário, construção, geração local de monstros, missões e cerco ainda não estão disponíveis no iOS.

## Como gerar o `.ipa` não assinado (sem Mac e sem chave Apple)

1. Suba o conteúdo da pasta `Unity/PindoramaIOS/` como raiz de um repositório GitHub.
2. Configure os secrets da sua licença **Unity Personal gratuita** no repositório:
   - `UNITY_LICENSE`
   - `UNITY_EMAIL`
   - `UNITY_PASSWORD`
3. Execute o workflow **Build iOS Unsigned IPA** (aba *Actions* → *Run workflow*).
4. Baixe o artifact **`WarOfPindorama-iOS-Unsigned-IPA`** (`WarOfPindorama-iOS-Unsigned.ipa`).
5. Os jogadores importam e assinam o `.ipa` diretamente no **ESign, GBox, Scarlet, Feather, AltStore ou Sideloadly**.
