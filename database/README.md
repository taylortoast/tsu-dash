# Database Scripts

Run scripts in numeric order.

`004_bootstrap_admin_template.sql` is required to grant the first TSU Chief account `IsActive = 1`, section `TSU`, and `IsAdmin = 1`.

`005_optional_seed_dev_data.sql` is optional sample data for local testing.

`006_reset_users_and_posts.sql` is a destructive development reset for the `Users` and `Posts` tables. It drops `Posts` first because `Posts` references `Users`.

`007_seed_tsu_posts.sql` inserts or updates realistic TSU Flight posts for the public-board-v2 ticker.

`008_seed_tsui_posts.sql` inserts or updates realistic TSUI posts for public-board column testing.
