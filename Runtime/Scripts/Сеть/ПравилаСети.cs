// Общие проверки сетевых запросов и объявлений.
internal static class ПравилаСети
{
    internal const double СрокОбъявления = 5;
    internal static bool ДопустимПорт(int порт) => порт >= 1 && порт <= 65535;
    internal static bool Просрочено(double сейчас, double объявление) => сейчас - объявление > СрокОбъявления;
    internal static bool РазрешёнЗапрос(ulong отправитель, ulong владелец, ulong сервер) =>
        отправитель == владелец || отправитель == сервер;
    internal static bool РазрешенаРассылка(ulong отправитель, ulong сервер) => отправитель == сервер;
}
