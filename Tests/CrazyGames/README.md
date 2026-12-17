# Локальные проверки CrazyGames

`verify-frame.cjs` проверяет установку CSS-рамки и расчёт размеров для четырёх окон. Запускать Node.js из корня проекта.

`verify-webgl.cjs` проверяет локально собранный WebGL в изолированном профиле Chromium. Путь к сборке передаётся через `DRILL_TEST_BUILD`; тестовая страница подменяет сетевой SDK заглушкой и не соединяется с CrazyGames. Дополнительные режимы: `DRILL_TEST_SAVE=1`, `DRILL_TEST_SETTINGS=1`, `DRILL_TEST_SHOP=1`, `DRILL_TEST_WORKSHOP=1`, `DRILL_TEST_TOUCH=1` и `DRILL_TEST_OFFLINE=1`. `DRILL_TEST_LOCALE` задаёт локаль заглушки. Модуль Playwright и Chrome можно указать через `PLAYWRIGHT_MODULE` и `CHROME_PATH`. Запускать из корня проекта.

В режиме `DRILL_TEST_SAVE=1` на чистом профиле проверяются старт, пауза, продолжение, пять команд вниз, завершение через тестовый вызов `TakeDamage` и перезагрузка. Проверка читает глубину из IndexedDB и отклоняет дробный остаток после полных шагов. С `DRILL_TEST_TOUCH=1` движение проверяется свайпами. На снимках `Temp/CrazyGamesCurrent-moved.png`, `Temp/CrazyGamesCurrent-results.png` и `Temp/CrazyGamesCurrent-save-reload.png` сравнить метры в забеге, в дробилке и после перезагрузки. На развилке надписи наград должны читаться раздельно.

Тест не проверяет серверы CrazyGames, синхронизацию APS между устройствами или производительность на реальной видеокарте. После проверки временную WebGL-сборку и скриншоты в Temp нужно удалить.
