import { defineConfig } from '@playwright/test';
export default defineConfig({testDir:'./e2e',testIgnore:'operations-live.spec.ts',fullyParallel:false,workers:1,timeout:45000,reporter:[['list'],['html',{open:'never'}]],use:{baseURL:'http://127.0.0.1:4200',channel:'msedge',trace:'off',screenshot:'only-on-failure',viewport:{width:1440,height:1000}}});
