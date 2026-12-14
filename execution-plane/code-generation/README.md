# Code generation

Generation is implemented in `execution-plane/project-generator`, compiled into `EodbFactory.Application`. There is no second generator process.

The only slice that writes source is the investor application. See `control-plane/workflows/code-generation.md`.
