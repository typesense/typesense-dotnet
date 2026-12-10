{
  description = "Development environment for typesense-dotnet";

  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixpkgs-unstable";

  outputs =
    { nixpkgs, ... }:
    let
      systems = [
        "aarch64-darwin"
        "aarch64-linux"
        "x86_64-linux"
      ];
      forAllSystems = f: nixpkgs.lib.genAttrs systems (system: f nixpkgs.legacyPackages.${system});
    in
    {
      devShells = forAllSystems (
        pkgs:
        let
          # The library also targets net8.0 and the example runs on it.
          dotnet =
            with pkgs.dotnetCorePackages;
            combinePackages [
              sdk_10_0
              runtime_8_0
            ];
        in
        {
          default = pkgs.mkShell {
            packages = [
              dotnet
              pkgs.typesense
            ];

            DOTNET_ROOT = "${dotnet}/share/dotnet";
          };
        }
      );
    };
}
