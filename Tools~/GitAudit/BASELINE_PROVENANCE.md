# Происхождение базы и исторических изменений

## G01 — подтверждённая Git-база, открытая история импорта

В корневом репозитории Witchy коммит `f7b02fb04048889576efd254fe1bbdbab47886d3` содержит `Assets/Runity` с tree ID `3985a309e2a6faaf3870c1c411656c8a50976a53`. Корневое дерево коммита Runity `a4e54cadf1e330facc801d19d8124546f8daa5de` имеет тот же ID. Проверка `git rev-parse f7b02fb:Assets/Runity` и `git rev-parse a4e54ca^{tree}` устанавливает полное равенство отслеживаемых Git деревьев, включая пути и режимы.

Это надёжная база для отслеживаемого состояния Witchy на указанном коммите. Она не доказывает момент или способ импорта, наличие прежнего манифеста или равенство физического дерева. Незакоммиченные данные и преобразования Unity остаются отдельными входами. Зафиксировать HEAD и физические хеши перед любым решением, проверить локальные отклонения вручную. Не объявлять манифест импортированным до согласованной операции.

## G10 — восстановлен перечень путей, исходные байты неизвестны

Журнал сеанса аудита `01a2bc04-02c5-7f00-82dd-f047f3ae1492`, строка 313 JSONL, содержит вывод `git -C .../Stage6B status --short` и diff stat при HEAD `9709a61`. Из вывода восстановлены 51 modified C# и 3 untracked теста. SHA-256 текста вывода в UTF-8 после декодирования JSONL `5663b368735bac422d89c9a18b9adc81d51c9599350a283b84af1b337bf55650`. Первоначальный CSV описывал статус Witchy, поэтому перечень Stage6B был пропущен.

Все 54 пути отличаются между `9709a61` и `e9d2830`, и между `9709a61` и `6b2da81`. У 2 путей blob первого и последнего коммитов различается. Это подтверждает включение путей в историю изменений, но не тождество прежнего незакоммиченного содержимого. Исходные SHA и байты в журнале не сохранены. Отсутствие потери данных нельзя доказать одной историей коммитов. Ничего не восстанавливать поверх текущего Stage6B.

Ниже указаны Git blob ID из зафиксированных коммитов. Прочерк означает отсутствие пути в дереве. Эти ID не являются хешами исторического рабочего файла.

| Статус | Путь | 9709a61 | e9d2830 | 6b2da81 |
|---|---|---|---|---|
| M | `Runtime/Scripts/Данные/Атрибуты.cs` | e58021b4212dbbde10d820c786168a1055321900 | 1ab40fd8cee6c08ab0a3e05feb4682bba32b4ee5 | 1ab40fd8cee6c08ab0a3e05feb4682bba32b4ee5 |
| M | `Runtime/Scripts/Кнопочки/RunityCustomObjects.cs` | 56c8e9d08c9f5d2a68e5543ab9dba3cdc1770ee4 | 2f677840af8493fc7777962dead1d85aa8a56e63 | 2f677840af8493fc7777962dead1d85aa8a56e63 |
| M | `Runtime/Scripts/Компоненты/АниматорИгрока.cs` | b67c6b0dce9b5c711b62831570877c81531591a1 | 34808d0d1d9063fc515d94b599eace209fdbd905 | b55aee1b2f6a30e256e38d72f6a0110c46370e49 |
| M | `Runtime/Scripts/Компоненты/Аптечка.cs` | 5524da1fe5f407724b9d7d271d553a9498cc0d6c | 2623c079ad4eeea76b3e8870f58d58c0cde42482 | 2623c079ad4eeea76b3e8870f58d58c0cde42482 |
| M | `Runtime/Scripts/Компоненты/БлокИнвентаря.cs` | 7c22cdb99d5a4e3a6f28cac6375cf0128bb13a12 | 3a986708b6fb8380dde6bb70be0580c330321946 | 3a986708b6fb8380dde6bb70be0580c330321946 |
| M | `Runtime/Scripts/Компоненты/Брождение.cs` | 9710f5a9ec51e0ae9725c0fbd6de7f3e902cab36 | 5cbc60caf0829fac5aa5d3d3f3179da2c4d6ece9 | 5cbc60caf0829fac5aa5d3d3f3179da2c4d6ece9 |
| M | `Runtime/Scripts/Компоненты/ВводТекста.cs` | b1edc26262d8ddaa49a98fdcae2e5c7221f1765b | b890fe16e55e86a4d688ce37764b15deb3e6c6d9 | b890fe16e55e86a4d688ce37764b15deb3e6c6d9 |
| M | `Runtime/Scripts/Компоненты/Взаимодействие.cs` | 182669318db1e10b894ef28f562a7152ec30f40e | 810a9d9bf736df3ceda84576e5547a5110b2588c | 810a9d9bf736df3ceda84576e5547a5110b2588c |
| M | `Runtime/Scripts/Компоненты/Видео.cs` | 2f05de4f22085882809803fd9c7549aadcd499c0 | a3118c77e04cc6222438a65daef808abbf3b7c80 | a3118c77e04cc6222438a65daef808abbf3b7c80 |
| M | `Runtime/Scripts/Компоненты/Вода.cs` | 554b4916e4abb90870e3c594b3031b0c32392dd0 | 8e05adec0c127143f5e9b57add87988f35a6020a | 8e05adec0c127143f5e9b57add87988f35a6020a |
| M | `Runtime/Scripts/Компоненты/ВыводЗначения.cs` | 4f4484ffb69c2efe084cd5f1c693821307ba9cb9 | f437726a7d9a90790708bf8e6f64ac926a2ef610 | f437726a7d9a90790708bf8e6f64ac926a2ef610 |
| M | `Runtime/Scripts/Компоненты/Галочка.cs` | 22c1c805a1f33a77ef1ac21fa3ad584d72b763c0 | 8131a33d5df7e3ca936bf47ff8c34b2b1e66d5e7 | 8131a33d5df7e3ca936bf47ff8c34b2b1e66d5e7 |
| M | `Runtime/Scripts/Компоненты/ГруппаЭлементов.cs` | 29a32d365618cbb0f70f738f3594d1aff7c4ba37 | 260671d8e0bb46a094245642b394fa23f7446afa | 260671d8e0bb46a094245642b394fa23f7446afa |
| M | `Runtime/Scripts/Компоненты/ЗонаЗдоровья.cs` | f8a9f03d80579e3c2590fba12ee73b7d0af920af | 6ec8bf55e317d76bbc203db459b082451a364142 | 6ec8bf55e317d76bbc203db459b082451a364142 |
| M | `Runtime/Scripts/Компоненты/Инвентарь.cs` | c7ed0c6a56a47ff66a57d3ec2461c1b1ba8b4cfa | 86ab940c34b73f1e3150635e15d3ff5b513f893a | 86ab940c34b73f1e3150635e15d3ff5b513f893a |
| M | `Runtime/Scripts/Компоненты/Камера.cs` | 1d5df9687b3550c5236dbdc531125c28b5fb64b0 | e569491599cedf5fa396b5aedddf80b72f061b6c | e569491599cedf5fa396b5aedddf80b72f061b6c |
| M | `Runtime/Scripts/Компоненты/КамераВокругИгрока.cs` | eadf1d8f685c8490ec7bc89107c48ce42b102982 | 1d820907f9a05b6b4b51244527b15841e056d628 | 1d820907f9a05b6b4b51244527b15841e056d628 |
| M | `Runtime/Scripts/Компоненты/Касание.cs` | 7eb39126dc34673652e3e0df2fdec9d803230a30 | 89c4c77a7f6fe6f0f1eaf1ccb4801472bdff71ed | 89c4c77a7f6fe6f0f1eaf1ccb4801472bdff71ed |
| M | `Runtime/Scripts/Компоненты/КнопкаИнтерфейса.cs` | 7b444e13a5561ba00edfbf8bd070e4a2c94f3984 | 9fd028e5e356ed4ac8a01afecdea9c400c4d2225 | 9fd028e5e356ed4ac8a01afecdea9c400c4d2225 |
| M | `Runtime/Scripts/Компоненты/Конвейер.cs` | 3116ce4d05bae0f39f16402da864d27869ac6155 | 1ed38c32da634754fc68a0b0be5b0b6bdbebade8 | 1ed38c32da634754fc68a0b0be5b0b6bdbebade8 |
| M | `Runtime/Scripts/Компоненты/Лестница.cs` | 18875bb327bbba349081b17d18607a6f1d917595 | 61fd8788390591d6ab6d5085991a8c39d5265f37 | 61fd8788390591d6ab6d5085991a8c39d5265f37 |
| M | `Runtime/Scripts/Компоненты/Луч.cs` | b340b2d5e4b896782d4a23d513f04d246298a713 | 840ce40fe860690c7b1b3100b97a4587ddb32e7b | 840ce40fe860690c7b1b3100b97a4587ddb32e7b |
| M | `Runtime/Scripts/Компоненты/НавигационноеПатрулирование.cs` | cf2499637abe7502667e6383ae0ba6e8579481e0 | a3f9da6b2166c8f400aa13ddf586740b9a76d886 | a3f9da6b2166c8f400aa13ddf586740b9a76d886 |
| M | `Runtime/Scripts/Компоненты/ОбзорМышкой.cs` | e1717965f6df9580f0a47fe2a9957a1e0b858a79 | e3a6769eb4dbdfd433f0795494c6958beb141326 | e3a6769eb4dbdfd433f0795494c6958beb141326 |
| M | `Runtime/Scripts/Компоненты/ОдносторонняяПлатформа.cs` | bdf0b4f1a71a7173afd449092aab0b0efd46f37f | 53900e25ac7e3237531203b11391d63dfe416d2e | 53900e25ac7e3237531203b11391d63dfe416d2e |
| M | `Runtime/Scripts/Компоненты/Патрулирование.cs` | 1bcd4ccae1f7b9322895ae8426c47775857294ec | 2f513a17003bfa56e6c415f9f3ff50db3b381b5a | 2f513a17003bfa56e6c415f9f3ff50db3b381b5a |
| M | `Runtime/Scripts/Компоненты/Передвижение2D.cs` | c76601cbaa214c778a8bf436ec1dcef024ced29a | c778b408ef37b1b69ba6267a82c214229f9de068 | c778b408ef37b1b69ba6267a82c214229f9de068 |
| M | `Runtime/Scripts/Компоненты/Перемещение.cs` | 171c163bdf0c72ea0add12ca5de58cf0d10ba7e7 | ec280275f5cca31cfbdbe3937d35ba7b347a520d | ec280275f5cca31cfbdbe3937d35ba7b347a520d |
| M | `Runtime/Scripts/Компоненты/ПолеЗрения.cs` | a86d62f23043f1acf371692662a1c3ae271cb872 | 37df2e398c35f8c7c94548f92ff114da71316615 | 37df2e398c35f8c7c94548f92ff114da71316615 |
| M | `Runtime/Scripts/Компоненты/ПорогКоординаты.cs` | 97d6b5174e9f357745c27ee1b8f4637da2ef201f | bff82ee716d4dcbfde28148f0024946ea54ee2c4 | bff82ee716d4dcbfde28148f0024946ea54ee2c4 |
| M | `Runtime/Scripts/Компоненты/Преследователь.cs` | 499ee0349878646454a1fc19df7124e9d71af9ca | 1ec838b5ce5ab49fc5fc54057008f486e964d3a2 | 1ec838b5ce5ab49fc5fc54057008f486e964d3a2 |
| M | `Runtime/Scripts/Компоненты/ПрефабыСохранений.cs` | 8789671e31bdc5bb3dc08da7bcb22aab632c62ae | 5fabb8335244f3e9141328e9f05f750e379f4ad8 | 5fabb8335244f3e9141328e9f05f750e379f4ad8 |
| M | `Runtime/Scripts/Компоненты/Пружина2D.cs` | ba27111824c6ffe9cc0ae46ac06bfce120412ad9 | 81a95dcb926666ba214f3c0addd835c61006b289 | 81a95dcb926666ba214f3c0addd835c61006b289 |
| M | `Runtime/Scripts/Компоненты/Прыжок.cs` | 93076832742ad2dc72a0a600a9dc59dfb9d00c11 | f4793610c78b09a73e75e4dac922c2c05a32d07b | f4793610c78b09a73e75e4dac922c2c05a32d07b |
| M | `Runtime/Scripts/Компоненты/РеакцияНаКлавишу.cs` | 4b587f29ca701b0cd9d0e5921d6052aa7f26ae76 | d9322b0df68d5b6e80a1a010898c086ac84e7d02 | d9322b0df68d5b6e80a1a010898c086ac84e7d02 |
| M | `Runtime/Scripts/Компоненты/Свет2D.cs` | d03da823e7807c3bbdbea561014d057ab8fac306 | a8a63b0dda8af3443f16eec152e9ae536c4ccc95 | a8a63b0dda8af3443f16eec152e9ae536c4ccc95 |
| M | `Runtime/Scripts/Компоненты/СкрытиеВдали.cs` | 77380ac63e0563a0da56bf86ba08da32ff8980f1 | 18d0931b062f9309d2fbf07bc1b51e6e8f77c291 | 18d0931b062f9309d2fbf07bc1b51e6e8f77c291 |
| M | `Runtime/Scripts/Компоненты/СкрытиеЗаПрепятствиями.cs` | 66a61ae2b222127b3f4e6e8b6f827f985a1e1cc9 | 165ca440d4166875d5801fd6b68c2788739cb3cb | 165ca440d4166875d5801fd6b68c2788739cb3cb |
| M | `Runtime/Scripts/Компоненты/Спавнер.cs` | ded20e59227840a13bc4995b3884178004ea57e9 | 848ff2f3f531799da5bb5d106d9366f52f751219 | 848ff2f3f531799da5bb5d106d9366f52f751219 |
| M | `Runtime/Scripts/Компоненты/Тайлер.cs` | 47714f751baff3b23c90aeccd1ad63d3126b2457 | 6eec50e724a5d43c1fc0a49336b65751f6b700a6 | 6eec50e724a5d43c1fc0a49336b65751f6b700a6 |
| M | `Runtime/Scripts/Компоненты/Туман.cs` | fce9b8952d397e9624917e180a7c7f76fbc7f562 | 1325881521f033a7f6d20e6ffd1127cd19677a6d | 1325881521f033a7f6d20e6ffd1127cd19677a6d |
| M | `Runtime/Scripts/Компоненты/Управление.cs` | c07f6878a04d555abfbb65ce958d3466a16557db | b77e8bab58927d245411cdd0cf7261f2895b74f1 | b77e8bab58927d245411cdd0cf7261f2895b74f1 |
| M | `Runtime/Scripts/Компоненты/Частицы.cs` | 8041c340b8dc58936fc770500e43172bd6224e5c | a89f3223ab82c84187caca07c9385113c6e6149e | a89f3223ab82c84187caca07c9385113c6e6149e |
| M | `Runtime/Scripts/Компоненты/Чекпоинт.cs` | 553bfda283967f57ba3212d8ef24f75baebd44e8 | e753a5cc8a1592eab5a299bcd7ea028bb225df72 | e753a5cc8a1592eab5a299bcd7ea028bb225df72 |
| M | `Runtime/Scripts/Компоненты/Шарнир.cs` | ab6e1913651a0227d4d783ab2570b35370357234 | 422ef71f87db68b55b33f7dd7991c7e80ef6ea72 | 422ef71f87db68b55b33f7dd7991c7e80ef6ea72 |
| M | `Runtime/Scripts/Компоненты/Шарнир2D.cs` | 03b78ef118de507b3f209a7b833b9017edbcdfc9 | 2a9de3238619534cf51d73c67b2134ad8448a750 | 2a9de3238619534cf51d73c67b2134ad8448a750 |
| M | `Runtime/Scripts/Компоненты/ЭкранЗагрузки.cs` | 2132e9dff706ffeb4e5dd66d39ea024e7bae8912 | 54ff1d94ca67e23c3f5a73637cb42b9ed091f427 | 54ff1d94ca67e23c3f5a73637cb42b9ed091f427 |
| M | `Runtime/Scripts/Мамыпапы/RunityComponent.cs` | f993beb28f2a63f78e823d02873c8d522b9702d0 | df047ce0bf7fd65ece89f44db219fc1fa42dde63 | 0c523608b1c9c49f81f13a70e846ad841615c89f |
| M | `Runtime/Scripts/Мамыпапы/ПолитикаИнспектора.cs` | 4f2022d1a40cd6f99d955d71a526c229a14e3826 | 29075b285bb1dcbe1efb20d752782b8cdd147a04 | 29075b285bb1dcbe1efb20d752782b8cdd147a04 |
| M | `Runtime/Scripts/Мамыпапы/Эффектор2D.cs` | a2052e8c7836dbc71fc5335f2e6668831f529b5e | 040a4def7615a6c74cff9c2895b0a94af0d867d6 | 040a4def7615a6c74cff9c2895b0a94af0d867d6 |
| M | `Runtime/Scripts/Сеть/СетевойОбъект.cs` | c3347852f50aaa75e0cf665e56acf893a21bcb10 | 9cc3254c12310a370ad728333bab090e9fce1e9f | 9cc3254c12310a370ad728333bab090e9fce1e9f |
| ?? | `Tests~/Stage6BSafety.cs` | — | dad2a3dece0d768c0b2bd71df0f2a55eb2e9cd6d | dad2a3dece0d768c0b2bd71df0f2a55eb2e9cd6d |
| ?? | `Tests~/test_stage6b_graphics.py` | — | c6656bedcac2745bd326b6e705e2780a99c1aba2 | c6656bedcac2745bd326b6e705e2780a99c1aba2 |
| ?? | `Tests~/test_stage6b_shared.py` | — | 450dcf2d95495b98d3f077c5e80d0197ba2be867 | 450dcf2d95495b98d3f077c5e80d0197ba2be867 |
