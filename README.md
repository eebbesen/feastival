## feastival

An API for United States food holidays.

[See it in action!](https://feastival-flex.azurewebsites.net/api/year)

![tests](https://github.com/eebbesen/feastival/actions/workflows/test.yml/badge.svg)

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=eebbesen_feastival&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=eebbesen_feastival)

### year

https://AZURE_DOMAIN_PREFIX.azurewebsites.net/api/year provides all holidays for the year

### month-day

Given DATE_PORTION is any of `MM-DD`, `MM-D`, `MM`, `M`. `/` may be used to separate day and month as well `-`.

https://AZURE_DOMAIN_PREFIX.azurewebsites.net/api/month-day?filter=DATE_PORTION provides
* all holidays for a date when `MM-DD` is provieded (e.g., `05-21`)
* all holidays for a block of days in a month when `MM-D` is provided (e.g., `05-2`)
* all holidays for a month when `MM` is provided (e.g., `05`)
* all holidays for a block of months when `M` is provided (e.g., `0`)

### today

https://AZURE_DOMAIN_PREFIX.azurewebsites.net/api/today provides all holidays for today. "Today" rolls over at midnight Central time (America/Chicago), and `today`, `year` and `month-day` read the data file for the current year in Central time

### range

https://AZURE_DOMAIN_PREFIX.azurewebsites.net/api/range?startDate=MM-dd&endDate=MM-dd provides all holidays between the start and end dates. The start date is in the current year (Central time). If the end date falls earlier in the calendar than the start date, the range wraps into the next year, e.g. `startDate=12-30&endDate=01-01`. Days in a year that has no data file yet come back as empty lists. Ranges can cover at most 366 days

No date portions and no year allowed, just `MM-dd`

### about

https://AZURE_DOMAIN_PREFIX.azurewebsites.net/api/about provides the version and commit sha

## versioning

The version comes from git tags via [MinVer](https://github.com/adamralph/minver), so there's no version number to edit. To release, tag the commit and push the tag:

```bash
$ git tag 1.2.0
$ git push origin 1.2.0
```

A tagged commit builds as `1.2.0`. Later untagged commits build as `1.2.1-alpha.0.N`, where N is the number of commits since the tag. `/api/about` appends the commit sha. Builds need the tags, so GitHub Actions checkouts use `fetch-depth: 0`. A build without git history reports `0.0.0-alpha.0`.

## run

Requires .NET 10 SDK and Azure Functions Core Tools.

```bash
$ cd Feastival
$ func start
```

http://localhost:7071/api/year

## test

```bash
$ cd FeastivalTest
$ dotnet test --settings tests.runsettings --collect "XPlat Code Coverage"
```

### parse test coverage
To view tests in HTML, install `reportgenerator` (once) https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-code-coverage?tabs=linux

    $ dotnet tool install -g dotnet-reportgenerator-globaltool

and add it to your path

    $ export PATH="$PATH:/Users/username/.dotnet/tools"

then after each test run

```bash
$ reportgenerator \
    -reports:"./FeastivalTest/TestResults/{guid}/coverage.opencover.xml" \
    -targetdir:"FeastivalTest/coveragereport" \
    -reporttypes:Html
```

### sonar

The sonar GitHub action will fail unless SONAR_TOKEN is set as a secret

## setup notes

* followed https://learn.microsoft.com/en-us/azure/azure-functions/functions-create-function-app-portal?pivots=programming-language-csharp
    * created things in Azure first
    * created app using Visual Studio Code
    * added Application Insights instrumentation
        * but needed to add additional packages from what documentation stated to make it work
            * `using Microsoft.Azure.Functions.Worker;`
            * `using Microsoft.Extensions.DependencyInjection;`
        * removed Resource restriction on logging from host.json
    * deployed using Visual Studio Code and the Deploy to Function App option
    * Log Stream took a bit to show up, but it eventually did
    * needed to use VS Code to generate token as part of URL for the URL to work with the default `AuthorizationLevel`

### Azure deployment via GitHub Actions
Create deployer via the Azure CLI

```bash
az ad sp create-for-rbac --name NAME \
  --role contributor \
  --scopes /subscriptions/SUBSCRIPTION/resourceGroups/RESOURCE_GROUP \
  --sdk-auth
```

For deployments to succeed the following Azure secrets need to be populated in GitHub:
* CLIENT_ID_SECRET
* SUBSCRIPTION_ID_SECRET
* TENANT_ID_SECRET

then in Azure Portal create application registration credential linked to your GitHub repository

### Azure deployment via az cli

```bash
cd Feastival
func azure functionapp publish <appname>
```

## sources
* https://foodiegiggles.com/food-holidays-calendar
* https://nationaldayfood.com/all-national-food-days/


## days that shift every year
* National Fruitcake Toss Day (first Saturday in January)
* National Chili Day (fourth Thursday in February)
* National Surf and Turf Day (02/29 in leap years, otherwise shifting depending on year; 02/28 used in other years)
* National Pancake Day (IHOP) (first Tuesday in March, starting 2026)
* National Burrito Day (first Thursday in April)
* National Pizza Party Day (third Friday in May)
* National Doughnut Day (first Friday in June; also on 11/05)
* National Hot Dog Day (third Wednesday of July)
* National Ice Cream Day (third Sunday of July)
* National French Fry Day (second Friday in July)
* World Kebab Day (second Friday in July)
* National Refreshment Day (fourth Thursday in July)
* National Chili Dog Day (last Thursday in July)
* National IPA Day (first Thursday in August)
* National Taco Day (first Tuesday in October)
