# TradeLiga

Учебный маркетплейс игровых товаров на ASP.NET Core MVC и PostgreSQL. Расчёты выполняются в демо-рублях.

## Локальный запуск

Для запуска нужны .NET SDK 10 и доступ к PostgreSQL на хостинге с уже настроенной схемой TradeLiga. На каждом компьютере откройте каталог с файлом TradeLiga.csproj и укажите параметры подключения, выданные хостингом.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=YOUR_HOST;Port=5432;Database=YOUR_DATABASE;Username=YOUR_USER;Password=YOUR_PASSWORD"
dotnet run --launch-profile https
```

## Категории игр

Для существующей базы один раз выполните [SQL для таблицы категорий](TradeLiga/Data/Sql/game-categories.sql) в pgAdmin. Модератор или администратор открывает «Модерация» → «Создать категорию игр» и загружает обложку. Созданную категорию продавец может выбрать при публикации лота. Если продавец добавил свои фотографии, они отображаются первыми.

Изображения для встроенных категорий сохранены локально. Источники — [Minecraft](https://www.minecraft.net/en-us/about-minecraft) и страницы издателей в Steam для [Dota 2](https://store.steampowered.com/app/570/), [Factorio](https://store.steampowered.com/app/427520/), [Rocket League](https://store.steampowered.com/app/252950/), [Stardew Valley](https://store.steampowered.com/app/413150/) и [Terraria](https://store.steampowered.com/app/105600/).

## Как показать сделку на защите

1. Войдите как продавец, откройте `/Lots/Create` и создайте лот за 150 демо-рублей. Выберите игру и прикрепите обложку.
2. Войдите как модератор и одобрите этот лот на странице `/Moderation`. В приватном окне откройте главную страницу и найдите его через поиск.
3. Как покупатель откройте лот и нажмите «Купить за демо-рубли». У нового покупателя на балансе 1000 ₽. После покупки останется 850 ₽. Откроется переписка с продавцом.
4. Под продавцом откройте продажу через профиль, отправьте сообщение покупателю и отметьте заказ выполненным. Под покупателем откройте карточку сделки из чата, подтвердите получение и оставьте отзыв.
5. Откройте публичную страницу продавца из лота. Там появятся отзыв покупателя и завершённая продажа. Если у продавца до сделки было 1000 ₽ и других операций не проводили, баланс составит 1150 ₽.

## Подтверждение регистрации по почте

Чтобы новые пользователи подтверждали адрес шестизначным кодом, настройте SMTP с поддержкой STARTTLS. Для локальной разработки укажите параметры через User Secrets.

```powershell
dotnet user-secrets set "RegistrationMail:Host" "smtp.example.org"
dotnet user-secrets set "RegistrationMail:Port" "587"
dotnet user-secrets set "RegistrationMail:From" "tradeliga@example.org"
dotnet user-secrets set "RegistrationMail:Username" "YOUR_SMTP_USER"
dotnet user-secrets set "RegistrationMail:Password" "YOUR_SMTP_PASSWORD"
dotnet user-secrets set "RegistrationMail:Enabled" "true"
```

На сервере эти параметры можно передать переменными окружения, заменив двоеточие двойным подчёркиванием. Код действует десять минут в браузере, из которого начата регистрация. Ожидающие регистрации хранятся в памяти одного экземпляра приложения. После его перезапуска регистрацию нужно начать заново. По умолчанию учебный проект допускает регистрацию без почтового сервера.
