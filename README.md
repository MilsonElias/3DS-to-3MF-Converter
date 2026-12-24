<p align="center">
  <img src="assets/banner.jpg" alt="3DForge — Conversor para Impressão 3D" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/MilsonElias/3DS-to-3MF-Converter/releases/latest">
    <img src="https://img.shields.io/badge/Download-Windows%2064--bit%20(.exe)-06B6D4?style=for-the-badge&logo=windows" alt="Download Windows 64-bit" />
  </a>
  <img src="https://img.shields.io/badge/Entrada-3DS%20%7C%20OBJ%20%7C%20STL%20%7C%20PLY%20%7C%203MF-6366F1?style=for-the-badge" alt="Formatos de Entrada" />
  <img src="https://img.shields.io/badge/Sa%C3%ADda-3MF%20%7C%20STL%20%7C%20OBJ-10B981?style=for-the-badge" alt="Formatos de Saída" />
</p>

# 3DForge — Conversor 3D para Impressão 3D (Windows)

Conversor desktop nativo e 100% offline feito especialmente para preparar arquivos 3D para **impressoras 3D** (**Bambu Studio**, **PrusaSlicer**, **OrcaSlicer**, **Cura**, **Creality Print**, **Chitubox** e **Lychee**).

## Formatos Suportados
- **Entrada (detecção automática)**: `.3ds`, `.obj` *(+ `.mtl`)*, `.stl` *(binário e ASCII)*, `.ply`, `.3mf`
- **Saída pronta para fatiadores**: **`.3mf`** *(recomendado, com prévia 3D no Windows Explorer)*, **`.stl`** *(binário universal)* e **`.obj`**

## Recursos para Impressão 3D
- **Prévia 3D no Windows Explorer**: gera e embute automaticamente a miniatura oficial `Metadata/thumbnail.png` nos arquivos `.3mf` salvos.
- **Verificação de estanqueidade (Watertight)**: informa se a malha está fechada e pronta para fatiar ou se há arestas abertas.
- **Dimensões reais em `mm` + Volume em `cm³`**: exibe `X × Y × Z mm` e alerta caso a peça esteja fora de escala.
- **Escolha flexível do local de salvamento**: perguntar ao clicar em **Converter**, usar pasta fixa ou salvar na pasta original.
- **Apoiar na mesa (`Z = 0`) ativado por padrão**: centraliza X/Y e encosta a base do modelo em `Z = 0`.
- **Conversão rápida de escala**: atalhos `1×`, `10×` *(cm→mm)*, `25.4×` *(pol→mm)*, `1000×` *(m→mm)* e **Ajustar maior lado (mm)**.
- **Reparo automático**: soldagem de vértices duplicados, remoção de faces degeneradas, correção de normais/volume e preservação de cores e texturas (`TGA/BMP → PNG`) no `.3mf`.

## Como Usar
1. Baixe **`3DSto3MFConverter.exe`** na aba [Releases](https://github.com/MilsonElias/3DS-to-3MF-Converter/releases/latest) e dê duplo clique *(executável único, sem dependências)*.
2. Escolha o formato de saída no topo (**`3MF`**, **`STL`** ou **`OBJ`**) e ajuste as opções à direita.
3. Arraste seus arquivos ou pastas para a janela e clique em **`▶ Converter`**.

### Modo Linha de Comando (CLI)
```powershell
.\3DSto3MFConverter.exe --cli --3mf --size 120 --out "C:\Impressao" "peca.3ds" "modelo.obj"
```

## Como Recompilar
Execute `build.bat` no Windows (utiliza o compilador C# nativo `csc.exe` do .NET Framework 64-bit, sem precisar instalar SDKs externos).
