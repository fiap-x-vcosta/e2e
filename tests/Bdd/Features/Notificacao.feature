# language: pt
Funcionalidade: Notificação por e-mail no compose e2e
  Como sistema FIAP X
  Quero registrar e-mails no outbox após eventos de domínio
  Para validar sucesso, falha de triagem e ausência em cancelamento (stub, sem SendGrid)

  Cenário: Sucesso de processamento gera e-mail Sent
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo de amostra para upload
    Então o upload é aceito com um videoId
    Quando o processamento conclui o vídeo
    Então a listagem mostra status "Sucesso"
    E o outbox de e-mail do usuário tem template "VideoProcessamentoSucesso" com status Sent

  Cenário: Falha na triagem gera e-mail Sent
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um arquivo inválido para upload
    Então o upload é aceito com um videoId
    Quando a triagem rejeita o vídeo
    Então a listagem mostra status "RejeitadoNaTriagem"
    E o outbox de e-mail do usuário tem template "VideoUploadFalha" com status Sent

  Cenário: Cancelamento não gera e-mail
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando envio um vídeo longo de amostra para cancelamento
    Então o upload é aceito com um videoId
    Quando a triagem conclui o vídeo
    Quando o handoff do processamento está disponível
    Quando o processamento está em andamento
    Quando solicito cancelamento do vídeo
    Então o cancelamento é aceito
    Quando o cancelamento é confirmado
    Então a listagem mostra status "Cancelado"
    E o outbox de e-mail do usuário permanece vazio
