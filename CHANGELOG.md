# Changelog

All notable changes are listed here, newest first. The format follows [Keep a Changelog](https://keepachangelog.com/).

## [Unreleased]

## [0.4.0] - 2026-12-10

### Added

- Machine power draw. Each machine that consumes power lists its maximum draw in watts of an `Electricity` item. Definitions that use it list `power` in `requiredFeatures`, so Factory Planner needs a version that supports it.
- The Endless Miners, as machines with a recipe that has no inputs and yields one item per mining interval.

### Changed

- A building that crafts several recipe families at different speeds is one machine with a speed per family, instead of one machine per speed. Definitions that use it list `machineFamilySpeeds` in `requiredFeatures`, so Factory Planner needs a version that supports it.

## [0.3.0] - 2026-12-07

### Changed

- Output chance is exported as `chance` instead of being multiplied into the amount. Definitions that use it list `outputChance` in `requiredFeatures`, so Factory Planner needs a version that supports it.

## [0.2.0] - 2026-12-02

### Added

- `extractor.version` in the export index, so Factory Planner can show when an update exists.

## [0.1.0] - 2026-11-30

First release. Exports FOUNDRY items, machines, recipes, and icons for Factory Planner.

[Unreleased]: https://github.com/caneva20/factory-planner-extractor-foundry/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/caneva20/factory-planner-extractor-foundry/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/caneva20/factory-planner-extractor-foundry/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/caneva20/factory-planner-extractor-foundry/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/caneva20/factory-planner-extractor-foundry/releases/tag/v0.1.0
