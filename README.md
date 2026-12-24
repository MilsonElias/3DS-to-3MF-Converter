# 3DForge — Conversor 3D para Impressão 3D (Windows)

Conversor desktop nativo e offline feito especificamente para preparar modelos 3D para **impressoras 3D** (Bambu Studio, PrusaSlicer, OrcaSlicer, Cura, Creality Print, Chitubox, Lychee).

## Formatos Suportados
- **Entrada (automática)**: `.3ds`, `.obj` (+ `.mtl`), `.stl` (binário e ASCII), `.ply`, `.3mf`
- **Saída para fatiadores**: **`.3mf`** (recomendado), **`.stl`** (binário universal), **`.obj`**

## Recursos para Impressão 3D
- **Verificação de estanqueidade (Watertight)**: identifica automaticamente se a peça está fechada e pronta para fatiar ou se possui arestas abertas.
- **Dimensões reais em `mm` + Volume em `cm³`**: exibe `X × Y × Z mm` e alerta se o modelo estiver fora de escala (muito pequeno ou maior que a mesa padrão).
- **Apoiar na mesa (`Z = 0`) ativado por padrão**: centraliza X/Y e apoia a base do objeto em `Z = 0`.
- **Conversão rápida de escala**: atalhos `1×`, `10×` (cm→mm), `25.4×` (pol→mm), `1000×` (m→mm) e **Ajustar maior lado (mm)**.
- **Reparo automático**: soldagem de vértices duplicados, remoção de faces degeneradas, correção de normais/volume e preservação de cores/texturas no `.3mf`.

## Como Usar
1. Dê duplo clique em **`3DSto3MFConverter.exe`**.
2. Selecione o formato de saída no topo (**`3MF`** ou **`STL`**).
3. Arraste seus arquivos ou pastas para a janela e clique em **`📂`** ou **`📦 Exportar .ZIP`** para abrir no seu fatiador.

### Modo CLI
```powershell
.\3DSto3MFConverter.exe --cli --3mf --size 120 --out "C:\Impressao" "peca.3ds" "modelo.obj"
```
