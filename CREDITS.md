# 사용한 에셋

## 외부 에셋

### 모델

모두 **CC0 1.0** (출처 표시 의무 없음, 상업적 이용 가능)입니다. 라이선스 원문: https://creativecommons.org/publicdomain/zero/1.0/

| 에셋 | 버전 | 제작자 | 제작자 페이지 | 받은 파일 | 받은 날 |
|---|---|---|---|---|---|
| City Kit (Suburban) | 2.0 | Kenney | https://kenney.nl/assets/city-kit-suburban | https://opengameart.org/sites/default/files/kenney_city-kit-suburban_2.0.zip | 2026-12-26 |
| City Kit (Commercial) | 2.1 | Kenney | https://kenney.nl/assets/city-kit-commercial | https://opengameart.org/sites/default/files/kenney_city-kit-commercial_2.1.zip | 2026-12-26 |
| City Kit (Roads) | 2.2 | Kenney | https://kenney.nl/assets/city-kit-roads | https://opengameart.org/sites/default/files/kenney_city-kit-roads_2.2.zip | 2026-12-26 |
| Car Kit | 3.1 | Kenney | https://kenney.nl/assets/car-kit | https://opengameart.org/sites/default/files/kenney_car-kit_3.1.zip | 2026-12-26 |

- 쓰는 모델만 `Assets/_Project/Art/Kenney/`에 넣었습니다.
- `Assets/_Project/Art/Textures/`의 `suburban_*.png`, `commercial_*.png`는 Kenney 팔레트의 색을 바꾼 것입니다 (`Tools/make_textures.py`).

### 폰트

| 에셋 | 제작자 | 라이선스 | 받은 파일 | 받은 날 |
|---|---|---|---|---|
| 주아 (Jua) | The Jua Project Authors | SIL Open Font License 1.1 (전문: `Assets/_Project/Art/Fonts/OFL.txt`) | https://github.com/google/fonts/tree/main/ofl/jua | 2026-12-26 |

### 소리

모두 **CC0 1.0**입니다. `Assets/_Project/Audio/`에 쓰는 것만 이름을 바꿔 넣었습니다.

| 에셋 | 제작자 | 페이지 | 받은 파일 | 쓴 곳 | 받은 날 |
|---|---|---|---|---|---|
| Cozy Puzzle Title | MintoDog | https://opengameart.org/content/cozy-puzzle-title | cozy_puzzle_title_bpm95.ogg | `music_title` | 2026-12-26 |
| Cozy Puzzle In-Game 1 | MintoDog | https://opengameart.org/content/cozy-puzzle-in-game-1 | cozy_puzzle_in-game_1_bpm118.ogg | `music_drive` | 2026-12-26 |
| Interface Sounds 1.0 | Kenney | https://opengameart.org/content/interface-sounds | kenney_interfaceSounds.zip | `click` `accept` `star` `delivered` `failed` `violation` `tick` | 2026-12-26 |
| 100 CC0 SFX | rubberduck | https://opengameart.org/content/100-cc0-sfx | 100-CC0-SFX_0.zip | `crash_*` `bump_*` | 2026-12-26 |
| 40 CC0 water / splash / slime SFX | rubberduck | https://opengameart.org/content/40-cc0-water-splash-slime-sfx | water-splash-slime-sfx.zip | `splash_*` | 2026-12-26 |

## 직접 만든 것

엔진·브레이크·부스터·바람·빗소리(코드로 계산해서 만듦, `GameAudio.cs`), 오토바이와 배달원, 냄비와 국물, 한글 간판(폰트 없이 획을 직접 그림), 노면 무늬, 노을 하늘 셰이더
