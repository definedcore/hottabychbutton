# Публикация на GitHub

## Создание репозитория
1. Создать публичный репозиторий `HottabychInternet`.
2. Загрузить содержимое этой папки в корень репозитория.
3. Проверить README, лицензию и структуру каталогов.

## Подготовка бинарного релиза
1. Собрать проект в Visual C# 2008 Express: Release / x86.
2. Создать `Build/` рядом с `Source/`.
3. Скопировать `Source/bin/Release/HottabychInternet.exe` в `Build/`.
4. Скопировать `Source/bin/Release/Resources/` в `Build/Resources/` (либо скопировать папку `Source/Resources/`, если IDE не перенесла content-файлы).
5. Установить совместимую с Windows XP версию Inno Setup 5 и открыть `Installer/setup.iss`.
6. Собрать установщик. Ожидаемый результат: `Installer/Output/HottabychInternetSetup.exe`.
7. Проверить установщик на чистой Windows XP SP3 и только после этого прикрепить EXE к GitHub Release `v1.0.0`.

## Что приложить к GitHub Release
- `HottabychInternetSetup.exe` — установщик.
- `HottabychInternet_Release_1_0_Source.zip` — исходный код и обои.

Не публиковать бинарник как «проверенный», пока он не прошёл тестирование на Windows XP SP3.
