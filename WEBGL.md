# 브라우저에서 Mosaic 실행하기

1. 빌드할 PC에서 Unity Hub로 Unity 6000.3.17f1과 Web Build Support 모듈을 설치하고 프로젝트를 연다.
2. File → Build Profiles에서 Web 플랫폼을 활성화한다. Web 프로필을 새로 만들었다면 Switch Profile을 누르고 에셋 임포트가 끝날 때까지 기다린다.
3. Mosaic → Web → Build and Run을 누른다. 저장된 MainScene을 빌드하면 로컬 브라우저가 열린다.
4. 게임 화면에서 컨베이어 드래그 배치와 회전을 확인하고, Enter로 운영을 시작해 물건이 이동하는지 확인한다.

공유하려면 빌드한 PC의 Builds/WebGL 폴더 내용 전체를 웹 서버에 올리고 접속 주소를 전달한다. 서버는 .wasm에 application/wasm을 보내고, 압축된 .gz 또는 .br 파일에는 각각 gzip 또는 br Content-Encoding을 보내도록 설정한다.

게임 변경을 반영하려면 최신 코드를 받은 뒤 3단계부터 반복한다.
