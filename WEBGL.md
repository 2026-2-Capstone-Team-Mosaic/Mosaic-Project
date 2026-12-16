# 브라우저에서 Mosaic 실행하기

1. 빌드할 PC에서 Unity Hub로 Unity 6000.3.17f1과 Web Build Support 모듈을 설치하고 프로젝트를 연다.
2. File → Build Profiles에서 Web 플랫폼을 활성화한다. Web 프로필을 새로 만들었다면 Switch Profile을 누르고 에셋 임포트가 끝날 때까지 기다린다.
3. Mosaic → Web → Build and Run을 누른다. 저장된 MainScene을 빌드하면 로컬 브라우저가 열린다.
4. 게임 화면에서 컨베이어 드래그 배치와 회전을 확인하고, Enter로 운영을 시작해 물건이 이동하는지 확인한다.

공유하려면 빌드한 PC의 Builds/WebGL 폴더 내용 전체를 웹 서버에 올리고 접속 주소를 전달한다. 서버는 .wasm에 application/wasm을 보내고, 압축된 .gz 또는 .br 파일에는 각각 gzip 또는 br Content-Encoding을 보내도록 설정한다.

게임 변경을 반영하려면 최신 코드를 받은 뒤 3단계부터 반복한다.

## Unity 없이 설치 툴바 미리보기

저장소 루트에서 Python 3.9 이상으로 실행한다.

```bash
python3 AgentScripts/preview_toolbar.py
```

브라우저에서 [로컬 미리보기](http://127.0.0.1:8765/)를 열고 터미널은 켜 둔다. 일차를 선택하면 그날까지 해금된 설비가 표시된다. 씬의 툴바 크기·간격, 패널 색과 블러, 버튼 크기·글자 크기, 설비 이름·가격을 저장할 때마다 브라우저에 반영된다.

미리보기는 설치 툴바의 외형을 확인하는 도구다. 컨베이어 모델은 이름과 가격으로 대신 표시한다. 버튼 색과 그리드 배경은 브라우저로 재현하며, 실제 Unity 렌더링과 입력은 WebGL 빌드에서 확인한다.
