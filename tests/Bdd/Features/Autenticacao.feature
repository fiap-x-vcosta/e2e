# language: pt
Funcionalidade: Autenticação no compose e2e
  Como sistema FIAP X
  Quero registrar, autenticar e resolver e-mail por userId
  Para validar o contrato do autenticacao-service no compose

  Cenário: Health, registro, login, JWKS e e-mail SystemApi
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    E o JWKS publica ao menos uma chave RSA
    Quando faço login com o mesmo e-mail e senha "senha-teste"
    Então recebo um JWT com o mesmo subject
    Quando consulto o e-mail do usuário via SystemApi
    Então o e-mail retornado é o e-mail registrado
