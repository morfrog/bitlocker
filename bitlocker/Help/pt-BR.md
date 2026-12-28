# BitLocker Manager

Um pequeno app para Windows que lista suas unidades do BitLocker e desbloqueia ou bloqueia várias de uma vez.

## O que ele faz

- Lista o tamanho e o status de cada unidade, se o Windows a desbloqueia automaticamente e se ela tem uma senha. Clique em uma coluna para ordenar por ela ou use o botão de filtro da coluna.
- Desbloqueia todas as unidades bloqueadas que você selecionar, usando uma senha ou uma chave de recuperação de 48 dígitos. **Ctrl+L** seleciona todas as unidades bloqueadas.
- Bloqueia unidades. Ele nunca força o fechamento de uma unidade enquanto há arquivos abertos.
- Desativa o desbloqueio automático, para que uma unidade continue bloqueada após uma reinicialização até você desbloqueá-la. O Windows Home não consegue fazer isso, então nele o app bloqueia a unidade sempre que o Windows inicia.
- Define uma senha em uma unidade que não tem nenhuma. No Windows Home, a senha funciona somente neste app. Veja [como criar uma unidade protegida por senha no Windows Home](#como-criar-uma-unidade-protegida-por-senha-no-windows-home).
- Funciona em inglês, alemão, francês, espanhol, italiano, português do Brasil, japonês e chinês simplificado. Ele usa o mesmo idioma do Windows, a menos que você escolha outro em **Configurações**.

> **Salve suas chaves de recuperação primeiro.** Sem uma senha ou chave de recuperação, não é possível abrir novamente uma unidade bloqueada. O Windows costuma salvar as chaves de recuperação na sua [conta Microsoft](https://account.microsoft.com/devices/recoverykey).

## Como instalar

Execute `BitLockerManager.msi`. Ele pergunta como o app deve ser executado:

- **Serviço e app** (Service and app) (recomendado): um serviço em segundo plano faz o trabalho. O app não precisa de direitos de administrador.
- **App autônomo** (Standalone app): não há serviço, e o app pede direitos de administrador sempre que você o abre.

Para mudar depois, desinstale o app e execute o instalador novamente. No Windows Home, você precisará então definir novamente as senhas das suas unidades, portanto guarde as chaves de recuperação delas.

A última página pode abrir o app para você.

Desinstalar o app desativa **Executar na inicialização**, e as unidades não são mais bloqueadas quando o Windows inicia. As senhas que funcionam somente neste app são mantidas, caso você o instale novamente. Para excluí-las também, remova cada uma antes, como descrito em [Senhas no Windows Home](#senhas-no-windows-home), ou exclua a pasta indicada lá.

Você também pode executar o app sem instalá-lo. Ele oferece a opção de instalar o serviço ou de ser executado de forma autônoma.

## Como criar uma unidade protegida por senha no Windows Home

O Windows Home não tem uma opção para ativar o BitLocker em uma unidade que você escolher. Mas, se o recurso Criptografia do dispositivo estiver ativado, o Windows pode criptografar sozinho uma nova partição na sua unidade interna. Este app pode então bloquear essa partição e abri-la com uma senha.

**A limitação do Windows Home:** o Windows abre a unidade sozinho sempre que inicia, e o Home não consegue desativar isso. O app pode bloqueá-la novamente logo em seguida, mas antes ela fica aberta por alguns segundos. O Windows Pro não tem essa limitação.

**1. Verifique se a Criptografia do dispositivo está ativada.** Abra **Configurações > Privacidade e segurança > Criptografia do dispositivo**. Se ela não aparecer na lista, você não entrou como administrador ou este PC não oferece suporte a ela. Sem ela, estas etapas não funcionarão. Ativá-la também criptografa a unidade do Windows, então verifique se você consegue encontrar também a chave de recuperação dessa unidade.

**2. Crie a partição.** Antes, faça backup de tudo o que for importante, pois isso altera sua unidade principal.

1. Clique com o botão direito do mouse no botão Iniciar e escolha **Gerenciamento de Disco**.
2. Clique com o botão direito do mouse na partição **C:**, escolha **Diminuir Volume** e insira o tamanho que você quer para a nova unidade, em MB (10240 são 10 GB).
3. Clique com o botão direito do mouse no novo espaço **Não Alocado**, escolha **Novo Volume Simples** e siga as etapas. Use NTFS e atribua uma letra de unidade.

**3. Espere o Windows criptografá-la.** Abra este app e pressione **Atualizar** até que o status da nova unidade seja **Desbloqueada**. **Criptografando** significa que ainda não terminou. Se continuar em **Não criptografada**, reinicie o Windows e verifique novamente. Não coloque nada privado nela até que esteja criptografada.

**4. Salve a chave de recuperação dela.** Cada unidade tem a sua. Encontre-a na sua [conta Microsoft](https://account.microsoft.com/devices/recoverykey) e guarde uma cópia em algum lugar que não seja este PC. **Definir senha** mostra o ID da chave que você deve procurar.

**5. Defina uma senha.** Selecione a unidade, pressione a seta ao lado de **Bloquear** e escolha **Definir senha**. Se você instalou o serviço, insira também a chave de recuperação da unidade, para mostrar que ela é sua. Depois faça um teste: pressione **Bloquear** e desbloqueie a unidade com a senha.

**6. Desative o desbloqueio automático.** Selecione a unidade, escolha **Desativar desbloqueio automático** no mesmo menu e siga as etapas. Como o Windows Home não permite isso, a unidade passa a ser bloqueada sempre que o Windows inicia. O serviço faz isso sozinho. Um app autônomo faz isso quando você entra no Windows, por isso ele ativa **Executar na inicialização** e **Executar minimizado** em **Configurações**. A coluna Desbloq. auto. passa a mostrar **Bloq. ao iniciar**. Para desfazer, escolha **Parar de bloquear na inicialização**.

**7. Reinicie e verifique se a unidade está bloqueada.** Depois abra este app para desbloqueá-la. Se um programa estava usando a unidade enquanto o Windows iniciava, ela continua aberta, e o app avisa isso quando você o abre.

Com um app autônomo, a unidade fica aberta até você entrar no Windows e, se outra pessoa entrar antes, ela poderá abrir o que está na unidade. O serviço bloqueia a unidade seja quem for que entre. Se você executar um app autônomo sem instalá-lo, o Windows pedirá direitos de administrador sempre que ele iniciar.

O Windows ainda guarda a própria chave da unidade na unidade do Windows. Bloquear na inicialização impede o acesso de outras pessoas no uso diário, mas não é tão seguro quanto realmente desativar o desbloqueio automático.

Depois de desbloqueada, a unidade fica aberta para qualquer pessoa que use o PC, e para qualquer programa, até você bloqueá-la. Não instale programas nela nem guarde nela arquivos de que o Windows precisa ao iniciar.

A senha funciona somente neste app. Veja em [Senhas no Windows Home](#senhas-no-windows-home) o que isso significa e como ela é protegida.

## Como as senhas são tratadas

A última senha que funcionou é mantida na memória, criptografada, até o app ser fechado, para que possa desbloquear a próxima unidade. Ela nunca é salva em disco.

Enquanto você não a está editando, a caixa de senha contém uma senha falsa do mesmo tamanho, para que um software que leia a caixa não consiga ver a verdadeira. A senha verdadeira volta quando você seleciona ou edita a caixa, ou pressiona o botão de olho, e é trocada novamente pela falsa após cinco segundos sem digitação.

Isso não protege contra software executado como administrador, nem enquanto você está digitando. Qualquer pessoa ao teclado pode pressionar o botão de olho.

### Senhas no Windows Home

O Windows Home não consegue adicionar senhas a unidades. Em vez disso, o app lê a chave de recuperação da unidade no Windows, criptografa-a com a sua senha e o chip de segurança (TPM) deste PC e a salva neste PC. Quando você digita a senha, o app descriptografa a chave de recuperação e desbloqueia a unidade com ela.

- Ela só funciona neste app, neste PC. Com um app autônomo, ela também só funciona na mesma conta do Windows. O Explorador de Arquivos e outros PCs ainda pedem a chave de recuperação.
- **Guarde a chave de recuperação também em outro lugar.** Se você esquecer a senha, reinstalar o Windows ou o TPM for redefinido, ela será a única forma de acesso.
- Os arquivos ficam em `C:\ProgramData\BitLocker drives`, que somente administradores podem abrir. O nome de cada arquivo é o ID da chave de recuperação.
- Para remover uma senha, escolha **Definir senha** e insira a chave de recuperação da unidade como a nova senha. O app então oferece a opção de excluir a senha que ele salvou.
- Uma cópia de um arquivo é inútil em outro PC, mesmo com a senha certa.
- Um software executado como administrador neste PC ainda poderia tentar adivinhar a senha, então use uma senha longa. Cada tentativa precisa de 512 MB de memória e leva cerca de um segundo.
- Alterar a senha não afeta cópias antigas do arquivo. Neste PC, elas ainda abrem com a senha antiga até que a chave de recuperação da unidade seja substituída.

A chave é criptografada com AES-256 e autenticada com HMAC-SHA256. As duas chaves usadas para isso precisam da senha, reforçada com scrypt (N = 2^19, r = 8, p = 1) e um salt aleatório, e de um segredo aleatório criptografado por uma chave RSA que nunca sai do TPM. Se não for possível usar o TPM, nada será salvo.

## Como o serviço é protegido

O app se comunica com o serviço por um pipe nomeado, que só funciona neste PC.

- Antes de enviar qualquer coisa, o app verifica com o Windows se o pipe pertence ao serviço instalado.
- O serviço verifica qual programa está fazendo a chamada. Precisa ser o app que está na pasta de instalação, que somente administradores podem alterar. Se o serviço for assinado, o app precisa ter a mesma assinatura.
- O app também precisa responder a um desafio aleatório, usando um segredo que o serviço cria sempre que inicia.
- Qualquer pessoa que tenha entrado neste PC pode usar o app para listar unidades, bloqueá-las, desbloqueá-las com a senha ou chave certa e desativar o desbloqueio automático.
- Definir uma senha, ou fazer com que uma unidade deixe de ser bloqueada na inicialização, exige a chave de recuperação da unidade ou a senha atual dela. O próprio serviço verifica isso. Depois de uma senha ou chave errada, ele espera um segundo antes de tentar outra.
- As versões assinadas se recusam a carregar bibliotecas que não tenham a mesma assinatura.

Isso não impede a ação de software executado como administrador. Um software executado com a sua conta ainda poderia adulterar o app enquanto ele está aberto ou ver o que você digita.
