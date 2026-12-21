# BrickShift

**Установщик Flycastrophe для TrimUI Brick TG3040** · Windows 10/11 x64 · 0.1.0-beta.1

[Скачать BrickShift.exe](https://github.com/bseleng/BrickShift/releases/download/brickshift-v0.1.0-beta.1/BrickShift-0.1.0-beta.1-Windows.exe) · [Релиз и SHA-256](https://github.com/bseleng/BrickShift/releases/tag/brickshift-v0.1.0-beta.1) · [Код установщика](brickshift)

BrickShift добавляет в меню Dreamcast ядро Flycastrophe из plorpOS 2.0.2. Штатный flycast2021 остаётся первым вариантом. Программа не форматирует карту, не меняет загрузчик и не трогает папки игр и сохранений. Это независимый проект для официальной ZyperOS 1.1.2 Brick. Прошивка и сторонние бинарные файлы в релиз не входят.

**Статус проверки.** Установка, повторная установка, восстановление ядра и побайтный откат проверены на ПК с файлами официального обновления Brick. Работа на физической карте и консоли, VMU, частота кадров и выключение пока не проверены. EXE без цифровой подписи. Используйте запасную карту.

## Установка

1. Если карта пустая, нижняя кнопка скачает официальный установщик ZyperOS и выделит его в Проводнике. Запустите его отдельно. **Запись базовой системы стирает выбранную карту.** Нужна версия 1.1.2 для Brick. Дайте консоли один раз загрузиться и полностью выключите её.
2. Сохраните на ПК копии Saves, .userdata и ZyperOS/systems.cfg. Подключите карту через картридер. Укажите корень раздела с папками ZyperOS и Roms. Нажмите **Проверить**.
3. Нажмите **Установить Flycastrophe**. При первом запуске потребуется около 144 МБ трафика и 60 МБ свободного места на карте. Не извлекайте её до сообщения о завершении.
4. Безопасно извлеките карту. В меню полки Dreamcast выберите **Core → flycastrophe**. Запустите собственную игру с начала кнопкой Y. Состояния разных ядер могут быть несовместимы.

## Откат и диагностика

Выберите flycast2021, выключите консоль и нажмите **Откатить** на ПК. Если консоль не загружается, используйте откат сразу на ПК. Резервная копия остаётся на карте в ZyperOS/systems.cfg.brickshift-original. Для ручного восстановления на той же версии верните её содержимое в systems.cfg. Программа отказывается заменять неизвестные конфигурации и чужие сборки ядра. Перед OTA выполните откат.

Файлы из официальных релизов проверяются по SHA-256 и сохраняются в `%LOCALAPPDATA%\BrickShift\0.1.0`. Для установки без сети можно заранее положить туда [plorpOS-v2.0.2-brick.zip](https://github.com/thwonp/plorpOS/releases/download/plorpos-v2.0.2/plorpOS-v2.0.2-brick.zip). При ошибке контрольной суммы проверьте версию и целостность загрузки.

## Сборка и тестирование

На Windows с .NET Framework 4.8 из корня репозитория в PowerShell

```powershell
./brickshift/build.ps1 -Tests
./brickshift/bin/BrickShiftTests.exe ./ZyperOS-v1.1.2-brick-update.zpk ./plorpOS-v2.0.2-brick.zip ./ZyperOS-brick-update.txt
```

Файлы для теста берутся из [ZyperOS 1.1.2](https://github.com/tarikbc/ZyperOS/releases/tag/v1.1.2) и [plorpOS 2.0.2](https://github.com/thwonp/plorpOS/releases/tag/plorpos-v2.0.2). Тест работает во временной папке. Сборка установщика не требует компиляции Linux.

## Источники и лицензии

Форк [ZyperOS](https://github.com/tarikbc/ZyperOS) от Tarik Caramanico. [Исходный README](README.upstream.md) · [LICENSE](LICENSE) · [NOTICE](NOTICE). Изменения от 21 декабря 2026 года находятся в brickshift/. Установщик использует готовое ядро [Flycastrophe](https://github.com/thwonp/Flycastrophe) и его лицензию из [сборки plorpOS](https://github.com/thwonp/plorpOS/blob/plorpos-v2.0.2/mk/build-flycastrophe-core.sh). Авторы исходных проектов не отвечают за поддержку BrickShift.
