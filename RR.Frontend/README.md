# RR.Frontend

This template should help get you started developing with Vue 3 in Vite.

## Recommended IDE Setup

[VSCode](https://code.visualstudio.com/) + [Volar](https://marketplace.visualstudio.com/items?itemName=Vue.volar) (and disable Vetur).

## Type Support for `.vue` Imports in TS

TypeScript cannot handle type information for `.vue` imports by default, so we replace the `tsc` CLI with `vue-tsc` for type checking. In editors, we need [Volar](https://marketplace.visualstudio.com/items?itemName=Vue.volar) to make the TypeScript language service aware of `.vue` types.

## Customize configuration

See [Vite Configuration Reference](https://vitejs.dev/config/).

## Project Setup

```sh
yarn
```

### Compile and Hot-Reload for Development

```sh
yarn dev
```

### Type-Check, Compile and Minify for Production

```sh
yarn build
```

### Lint with [ESLint](https://eslint.org/)

```sh
yarn lint
```

## Reusable search

`SearchComponent` calls an API-relative GET URL 100 ms after typing stops. The
endpoint should return a JSON array of objects. Search text is sent as `query`
unless `query-param` is set.

```vue
<SearchComponent
  title="Find a vendor"
  url="vendor/suggestions"
  :item-label="vendor => vendor.name"
  v-model:selected="selectedVendor"
  v-model:items="matchingVendors"
>
  <template #row="{ item }"><strong>{{ item.name }}</strong></template>
</SearchComponent>
```

Initialize the consumer's selected value to `null` and items list to `[]`.
Both bindings expose the original API objects. `item-label` supplies the
default row text and accessible label; the optional `#row` slot can render
custom markup or a component. The input shows only the typed query.
