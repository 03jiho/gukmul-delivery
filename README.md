# 국물 배달 대작전

식기 전에, 쏟기 전에! 오토바이로 뜨끈한 국물을 배달하는 3D 게임입니다. 하루 영업 시간 안에 최대한 많이 배달하세요. 배달할 때마다 시간이 늘어나지만, 거칠게 몰면 국물이 쏟아집니다.

**[지금 플레이하기](https://03jiho.github.io/gukmul-delivery/)** (컴퓨터 브라우저, 키보드 필요)

![시작 화면](Assets/WebGLTemplates/Gukmul/thumbnail.jpg)

## 조작

| 키 | 동작 |
|---|---|
| W / S | 가속 / 브레이크, 후진 |
| A / D | 방향 |
| Space | 드리프트 (꺾으면서. 국물이 덜 쏟아지고 부스터가 참) |
| Shift | 부스터 |
| R | 길로 돌아가기 (2초 잃음) |
| 1~4 | 영업 준비에서 정비 |
| Esc 또는 P | 멈춤 |

방향키와 게임패드도 됩니다.

## 직접 열어 보기

1. Unity 6000.6.2f1로 이 폴더를 엽니다.
2. `Assets/_Project/Scenes/Town.unity`를 열고 재생합니다.
3. 웹 빌드는 메뉴 `국물배달 > 웹 빌드`입니다. 결과는 `Builds/Web`에 생깁니다.

동네 씬은 코드로 만듭니다(메뉴 `국물배달 > 동네 씬(Town) 다시 만들기`). 속도, 핸들링, 쏟아지는 양은 `Assets/_Project/Settings`의 `BikeTuning`과 `SoupTuning`에서 바꿀 수 있습니다.

사용한 에셋과 라이선스는 [CREDITS.md](CREDITS.md), 개발 과정은 [PLAN.md](PLAN.md)에 있습니다.
