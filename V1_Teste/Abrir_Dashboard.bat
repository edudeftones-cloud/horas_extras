@echo off
REM Dashboard Horas Extras — Abre automaticamente
REM Clique duplo para abrir o painel com seus dados

setlocal enabledelayedexpansion

REM Detectar caminho do script
set "SCRIPT_DIR=%~dp0"
set "HTML_FILE=%SCRIPT_DIR%Abrir_Painel.html"

REM Validar se arquivo existe
if not exist "%HTML_FILE%" (
    echo ❌ ERRO: Arquivo Abrir_Painel.html nao encontrado!
    echo Certifique-se de que o arquivo esta na mesma pasta que este script.
    pause
    exit /b 1
)

REM Procurar navegador disponível (em ordem de preferência)
set "NAVEGADOR="

REM Tentar Chrome
if exist "C:\Program Files\Google\Chrome\Application\chrome.exe" (
    set "NAVEGADOR=C:\Program Files\Google\Chrome\Application\chrome.exe"
    goto abrir
)

if exist "C:\Program Files (x86)\Google\Chrome\Application\chrome.exe" (
    set "NAVEGADOR=C:\Program Files (x86)\Google\Chrome\Application\chrome.exe"
    goto abrir
)

REM Tentar Edge
if exist "C:\Program Files\Microsoft\Edge\Application\msedge.exe" (
    set "NAVEGADOR=C:\Program Files\Microsoft\Edge\Application\msedge.exe"
    goto abrir
)

REM Usar navegador padrão
if "%NAVEGADOR%"=="" (
    echo 📂 Abrindo Dashboard no navegador padrão...
    start "" "%HTML_FILE%"
    goto sucesso
)

:abrir
echo 📂 Abrindo Dashboard...
start "" "%NAVEGADOR%" "file:///%HTML_FILE:\=/%"

:sucesso
echo ✅ Dashboard aberto com sucesso!
echo.
echo 📝 Dicas:
echo   - Coloque seu arquivo XLSX em: 01_arquivos_brutos/
echo   - Clique em: Atualizar_Dados.bat
echo   - Recarregue esta pagina (F5) para ver os dados
echo.
echo ⚠️ Disclaimer: Documento gerencial, nao e parecer juridico.
echo Consulte seu advogado para temas legais.
echo.
timeout /t 3 /nobreak
exit /b 0
