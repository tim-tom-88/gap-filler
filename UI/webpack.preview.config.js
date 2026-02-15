const path = require("path");

module.exports = {
  mode: "development",
  devtool: "source-map",
  entry: {
    preview: "./src/preview/preview.tsx",
  },
  module: {
    rules: [
      {
        test: /\.tsx?$/,
        use: "ts-loader",
        exclude: /node_modules/,
      },
    ],
  },
  resolve: {
    extensions: [".tsx", ".ts", ".js"],
    alias: {
      bindings: path.resolve(__dirname, "src/preview/mocks/bindings.ts"),
      "cs2/api": path.resolve(__dirname, "src/preview/mocks/cs2-api.ts"),
      "mod.json": path.resolve(__dirname, "mod.json"),
    },
    modules: ["node_modules", path.join(__dirname, "src")],
  },
  output: {
    filename: "preview.js",
    path: path.resolve(__dirname, "preview-dist"),
    clean: true,
  },
};
