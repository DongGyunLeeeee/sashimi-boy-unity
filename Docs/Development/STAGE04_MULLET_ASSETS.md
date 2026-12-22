# Stage4 숭어 원본과 재생성

Stage4는 게임에 사용한 통숭어, 머리, 필렛, 회 한 점의 메시에 서로 다른 원본 모델과 표면 텍스처를 연결합니다. 원본 파일명, 크기, SHA-256과 Drive 파일 ID는 [원본 목록](STAGE04_MULLET_ASSETS.json)에 기록합니다. 원본은 숭어 에셋 폴더에서 확인할 수 있습니다. [숭어 원본 폴더](https://drive.google.com/drive/folders/1F9qeB23ypEvdOHU-AeqBfet84hF2BzN2)

4개의 FBX는 원본을 보존하고, 위치를 격자로 묶어 줄인 뒤 정점별 법선과 원본 면 코너의 UV를 포함한 OBJ를 생성합니다. Unity 생성기는 이 OBJ들로 손질 상태와 필렛 절단 메시를 만듭니다. 파생 OBJ의 열린 경계와 비다양체 모서리 수는 원본 목록에 함께 기록합니다. 텍스처 4개와 PCM 음원은 확인된 Drive 파일 바이트를 그대로 사용합니다.

원본을 준비한 경우 저장소 루트에서 Python 3.11 이상으로 OBJ 입력을 재현할 수 있습니다. Head, Fillet, Slice의 원본은 각각 같은 이름의 하위 폴더에 둡니다. 생성 결과는 새 폴더에 기록하며, 입력과 결과 모두 SHA-256으로 확인합니다.

```text
python Tools/Development/derive-stage04-mullet-meshes.py --whole "<통숭어 원본 FBX>" --parts "<Head, Fillet, Slice 원본의 상위 폴더>" --output "<새 출력 폴더>"
```

Unity 에셋과 Stage04 장면은 저장소 루트의 격리 작업 폴더에서 Unity 6000.4.0f1로 생성합니다. 손질 채보 원본과 시간 근거는 [숭어 채보 분석](STAGE04_RHYTHM_ANALYSIS.md)에 기록합니다.

```text
Unity.exe -batchmode -buildTarget StandaloneWindows64 -projectPath "<격리 작업 폴더>" -executeMethod SashimiBoy.EditorTools.Stage04PlayableAuthoring.ApplyBatch -logFile "<외부 로그>" -quit
```
